using Microsoft.EntityFrameworkCore;
using Sistema.Domain.Equipe.Entities;
using Sistema.Infrastructure.Data;

namespace Sistema.Infrastructure.Equipe;

/// <summary>
/// Gera a escala 5x2 de uma loja semana a semana (domingo a sábado), continuando o histórico.
/// Regras:
///  • 2 folgas por semana, nunca em dias seguidos — exceto o "fim de semana livre" (sáb+dom), 1 por pessoa em rodízio;
///  • domingo 8h–14h com 2 pessoas (1 em rodízio nas lojas de LojasUmaPessoaDomingo), duplas alternando (quem trabalhou há mais tempo entra), pausa de 15 min intercalada;
///  • convenção coletiva: ninguém trabalha dois domingos seguidos — se não houver 2 pessoas livres, o domingo fica com menos gente e sai aviso;
///  • seg–sáb: 1 abre (8h), 1 meio (10h), 1 fecha (21h); se sobrar gente vai para o meio; mínimo 2 por dia;
///  • quem fecha às 21h não entra às 8h no dia seguinte (nem no domingo);
///  • rodízio semanal dos horários (abre / meio / fecha / cobertura);
///  • 01/01 e 25/12 fechado (descanso a mais); 24/12 e 31/12 até 18h, todas às 8h com almoço escalonado.
/// Dias anteriores a "inicio" são lidos do banco e respeitados; só [inicio, fim] é gravado.
/// </summary>
public class GeradorEscalaService(SistemaDbContext db)
{
    private const string A = "A", M = "M", F = "F", S = "S", X = "X", H = "H", V = "V";
    private static readonly HashSet<string> Fechado = ["01-01", "12-25"];
    private static readonly HashSet<string> Vespera = ["12-24", "12-31"];

    // Rio Claro: uma pessoa por domingo, em rodízio (decisão da gestão, 22/12/2026).
    public static readonly Guid LojaRioClaro = Guid.Parse("6D7844D0-715E-42B4-8D11-5015F40394C5");
    private static readonly HashSet<Guid> LojasUmaPessoaDomingo = [LojaRioClaro];

    private static bool EhFechado(DateTime d) => Fechado.Contains(d.ToString("MM-dd"));
    private static bool EhVespera(DateTime d) => Vespera.Contains(d.ToString("MM-dd"));

    public record Resultado(int Dias, int Semanas, List<string> Avisos);

    public async Task<Resultado> GerarAsync(Guid empresaId, Guid lojaId, DateTime inicio, DateTime fim, CancellationToken ct = default)
    {
        inicio = inicio.Date; fim = fim.Date;
        if (fim < inicio) throw new InvalidOperationException("Período inválido.");

        var pessoas = await db.Usuarios.AsNoTracking()
            .Where(u => u.EmpresaId == empresaId && u.Ativo && u.LocalEstoqueId == lojaId && u.Perfil == "Atendente")
            .OrderBy(u => u.Nome).Select(u => u.Id).ToListAsync(ct);
        if (pessoas.Count < 3)
            throw new InvalidOperationException("A loja precisa de pelo menos 3 atendentes ativas para gerar a escala.");

        var semana0 = inicio.AddDays(-(int)inicio.DayOfWeek);
        var histIni = semana0.AddDays(-70);
        var antigos = await db.EscalasDia.AsNoTracking()
            .Where(e => e.EmpresaId == empresaId && e.LocalEstoqueId == lojaId && e.Data >= histIni && e.Data < inicio)
            .Select(e => new { e.UsuarioId, e.Data, e.Tipo, e.Horario }).ToListAsync(ct);
        var hist = new Dictionary<(Guid, DateTime), string>();
        foreach (var e in antigos) hist[(e.UsuarioId, e.Data.Date)] = Codigo(e.Tipo, e.Horario, e.Data);

        var gerado = new Dictionary<(Guid, DateTime), string>();
        var avisos = new List<string>();
        var semanas = 0;
        for (var w = semana0; w <= fim; w = w.AddDays(7))
        {
            var sol = ResolverSemana(pessoas, w, inicio, hist, avisos, LojasUmaPessoaDomingo.Contains(lojaId) ? 1 : 2)
                ?? throw new InvalidOperationException($"Não foi possível montar a semana de {w:dd/MM} com as regras atuais.");
            foreach (var (k, v) in sol) { hist[k] = v; if (k.Item2 >= inicio && k.Item2 <= fim) gerado[k] = v; }
            semanas++;
        }

        // grava: apaga o período da loja e insere o novo
        var velhos = await db.EscalasDia.Where(e => e.EmpresaId == empresaId && e.LocalEstoqueId == lojaId
            && e.Data >= inicio && e.Data <= fim).ToListAsync(ct);
        // falta/atestado já lançados são registro do que aconteceu: não apaga nem sobrescreve
        var ocorrencias = velhos.Where(e => e.Tipo is "Falta" or "Atestado" or "Ferias").Select(e => (e.UsuarioId, e.Data.Date)).ToHashSet();
        db.EscalasDia.RemoveRange(velhos.Where(e => e.Tipo is not ("Falta" or "Atestado" or "Ferias")));
        foreach (var grp in gerado.GroupBy(g => g.Key.Item2))
        {
            var dia = grp.Key;
            var trabalhando = grp.Where(g => g.Value is S or V).Select(g => g.Key.Item1).OrderBy(id => pessoas.IndexOf(id)).ToList();
            foreach (var ((uid, data), cod) in grp)
            {
                if (ocorrencias.Contains((uid, data.Date))) continue;
                var (tipo, horario, obs) = Texto(cod, trabalhando.IndexOf(uid));
                db.EscalasDia.Add(EscalaDia.Criar(empresaId, lojaId, uid, data, tipo, horario, obs));
            }
        }
        await db.SaveChangesAsync(ct);
        return new Resultado(gerado.Count, semanas, avisos);
    }

    // ── conversão código ⇄ texto ─────────────────────────────────────────
    private static (string Tipo, string? Horario, string? Obs) Texto(string cod, int ordem) => cod switch
    {
        X => ("Folga", null, null),
        H => ("Feriado", null, null),
        A => ("Trabalho", "8h–12h / 14h–18h", null),
        M => ("Trabalho", "10h–14h / 16h–20h", null),
        F => ("Trabalho", "11h–16h / 18h–21h", null),
        S => ("Trabalho", "8h–14h", ordem % 2 == 0 ? "pausa 10h30–10h45" : "pausa 11h30–11h45"),
        V => (ordem % 3) switch
        {
            0 => ("Trabalho", "8h–11h / 13h–18h", "almoço 11h–13h"),
            1 => ("Trabalho", "8h–12h / 14h–18h", "almoço 12h–14h"),
            _ => ("Trabalho", "8h–13h / 15h–18h", "almoço 13h–15h"),
        },
        _ => ("Trabalho", null, null),
    };

    private static string Codigo(string tipo, string? horario, DateTime data)
    {
        if (tipo == "Folga") return X;
        if (tipo == "Feriado") return H;
        var h = horario ?? "";
        if (h.Contains("21")) return F;
        if (h.StartsWith("10")) return M;
        if (data.DayOfWeek == DayOfWeek.Sunday) return S;
        if (EhVespera(data)) return V;
        return A;
    }

    private static bool ComecaCedo(string c) => c is A or S or V;

    // ── uma semana ──────────────────────────────────────────────────────
    private Dictionary<(Guid, DateTime), string>? ResolverSemana(List<Guid> P, DateTime w, DateTime inicio,
        Dictionary<(Guid, DateTime), string> hist, List<string> avisos, int porDomingo)
    {
        int n = P.Count;
        var datas = Enumerable.Range(0, 7).Select(i => w.AddDays(i)).ToArray();
        string? Hist(Guid p, DateTime d) => hist.TryGetValue((p, d), out var c) ? c : null;
        string? Fixo(int p, int d) => datas[d] < inicio ? Hist(P[p], datas[d]) : null;
        var prevSab = P.Select(p => Hist(p, w.AddDays(-1))).ToArray();

        // dupla de domingo desta semana e da próxima (quem trabalhou domingo há mais tempo)
        int UltimoDomingo(int p, DateTime antes, Dictionary<(Guid, DateTime), string> h)
        {
            for (var k = 1; k <= 10; k++)
                if (h.TryGetValue((P[p], antes.AddDays(-7 * k)), out var c) && c == S) return k;
            return 99;
        }
        int[] Dupla(DateTime dom, Dictionary<(Guid, DateTime), string> h, Func<int, bool> pode) =>
            Enumerable.Range(0, n).Where(p => pode(p) && UltimoDomingo(p, dom, h) > 1).OrderByDescending(p => UltimoDomingo(p, dom, h)).ThenBy(p => p).Take(porDomingo).ToArray();

        int[] dupla;
        var domFixo = Enumerable.Range(0, n).Where(p => Fixo(p, 0) is not null).ToList();
        if (domFixo.Count > 0) dupla = Enumerable.Range(0, n).Where(p => Fixo(p, 0) == S).ToArray();
        else dupla = Dupla(w, hist, p => prevSab[p] != F);
        var simul = new Dictionary<(Guid, DateTime), string>(hist);
        for (var p = 0; p < n; p++) simul[(P[p], w)] = dupla.Contains(p) ? S : X;
        var proxDupla = Dupla(w.AddDays(7), simul, _ => true);

        // fim de semana livre: entre quem folga no próximo domingo, quem teve há mais tempo
        int UltimoFdsLivre(int p)
        {
            for (var k = 0; k <= 10; k++)
            {
                var sab = w.AddDays(-1 - 7 * k);
                if (Hist(P[p], sab) == X && Hist(P[p], sab.AddDays(1)) == X) return k;
            }
            return 99;
        }
        // quem trabalha no próximo domingo não fecha o sábado: só libera alguém se sobrar outra pessoa para fechar
        var folgamProxDomingo = Enumerable.Range(0, n).Where(p => !proxDupla.Contains(p)).ToList();
        var fdsLivre = folgamProxDomingo.Count < 2 ? -1
            : folgamProxDomingo.OrderByDescending(UltimoFdsLivre).ThenBy(p => p).First();

        // papel base da semana (rodízio): evita repetir o papel da semana passada
        string Papel(int p, int semanasAtras)
        {
            var cont = new Dictionary<string, int> { [A] = 0, [M] = 0, [F] = 0 };
            for (var d = 1; d <= 6; d++)
                if (Hist(P[p], w.AddDays(d - 7 * semanasAtras)) is { } c && cont.ContainsKey(c)) cont[c]++;
            var mx = cont.MaxBy(kv => kv.Value);
            return mx.Value >= 3 ? mx.Key : "D";
        }
        var papeis = new List<string> { A, M, F };
        while (papeis.Count < n) papeis.Add("D");
        string[] baseP = new string[n]; var melhorCusto = int.MaxValue;
        foreach (var perm in Permutar(papeis))
        {
            var custo = 0;
            for (var p = 0; p < n; p++)
            {
                if (perm[p] == Papel(p, 1)) custo += 4;
                if (perm[p] == Papel(p, 2)) custo += 1;
                if (perm[p] == F && proxDupla.Contains(p)) custo += 20;    // fecha sábado → não pode abrir domingo
                if (perm[p] == "D" && dupla.Contains(p)) custo += 2;
            }
            if (custo < melhorCusto) { melhorCusto = custo; baseP = perm; }
        }

        var tipoDia = datas.Select(d => EhFechado(d) ? H : d.DayOfWeek == DayOfWeek.Sunday ? S : EhVespera(d) ? V : "N").ToArray();
        var abertos = Enumerable.Range(1, 6).Where(d => tipoDia[d] != H).ToArray();

        // candidatos de folga por pessoa (conjuntos de dias)
        var cands = new List<int[]>[n];
        for (var p = 0; p < n; p++)
        {
            cands[p] = [];
            var trabalhaDom = dupla.Contains(p);
            var precisa = trabalhaDom ? 2 : 1;            // quem folga domingo já tem 1
            foreach (var comb in Combinar(abertos, precisa))
            {
                var folgas = new HashSet<int>(comb); if (!trabalhaDom) folgas.Add(0);
                var ok = true;
                for (var d = 0; d < 7 && ok; d++)
                {
                    var fx = Fixo(p, d);
                    if (fx is null) continue;
                    if ((fx == X) != folgas.Contains(d) && fx != H) ok = false;
                }
                if (!ok) continue;
                // sem folgas seguidas dentro da semana
                for (var d = 0; d < 6 && ok; d++) if (folgas.Contains(d) && folgas.Contains(d + 1)) ok = false;
                if (!ok) continue;
                // sábado: quem folga no próximo domingo só folga sábado se for o fim de semana livre
                var sabAberto = tipoDia[6] != H;
                if (sabAberto && folgas.Contains(6) && !proxDupla.Contains(p) && p != fdsLivre) continue;
                if (sabAberto && p == fdsLivre && !folgas.Contains(6)) continue;
                cands[p].Add([.. folgas]);
            }
            if (cands[p].Count == 0) { avisos.Add($"Semana {w:dd/MM}: regra de folgas impossível para uma colaboradora."); return null; }
        }

        Dictionary<(Guid, DateTime), string>? melhor = null; var melhorScore = int.MaxValue;
        var escolha = new int[n][];
        var contador = 0;

        void Buscar(int p)
        {
            if (contador > 400000) return;
            if (p == n)
            {
                contador++;
                var score = 0;
                var trab = new List<int>[7];
                for (var d = 0; d < 7; d++)
                {
                    trab[d] = Enumerable.Range(0, n).Where(q => !escolha[q].Contains(d)).ToList();
                    if (tipoDia[d] == H) continue;
                    var alvo = tipoDia[d] == S ? porDomingo : 3;
                    var c = trab[d].Count;
                    if (tipoDia[d] != S && c < 2) return;   // domingo depende de quem pode (domingo alternado)
                    if (c < alvo) score += datas[d].DayOfWeek == DayOfWeek.Monday ? 60 : 100;
                    if (c > alvo) score += 5 * (c - alvo);
                }
                if (score >= melhorScore) return;
                var papeisDia = AtribuirPapeis(trab, tipoDia, baseP, prevSab, proxDupla, Fixo, out var custoPapel);
                if (papeisDia is null) return;
                score += custoPapel;
                if (score >= melhorScore) return;
                melhorScore = score;
                melhor = [];
                for (var q = 0; q < n; q++)
                    for (var d = 0; d < 7; d++)
                        melhor[(P[q], datas[d])] = tipoDia[d] == H ? H : escolha[q].Contains(d) ? X : papeisDia[d][q];
                return;
            }
            foreach (var c in cands[p]) { escolha[p] = c; Buscar(p + 1); }
        }
        Buscar(0);

        if (melhor is not null && tipoDia[0] == S && datas[0] >= inicio)
        {
            var nDom = Enumerable.Range(0, n).Count(q => melhor[(P[q], datas[0])] == S);
            if (nDom < porDomingo) avisos.Add($"Domingo {datas[0]:dd/MM}: {(nDom == 0 ? "ninguém" : "só 1 pessoa")} — as outras trabalharam no domingo anterior. Precisa de reforço.");
        }
        if (melhor is not null)
            for (var d = 1; d < 7; d++)
                if (tipoDia[d] != H && Enumerable.Range(0, n).Count(q => melhor[(P[q], datas[d])] is not X and not H) < 3)
                    avisos.Add($"{datas[d]:dd/MM}: só 2 pessoas na loja.");
        return melhor;
    }

    /// <summary>Papéis de cada dia (A/M/F; S no domingo; V na véspera) respeitando "fechou → não abre".</summary>
    private static Dictionary<int, string>[]? AtribuirPapeis(List<int>[] trab, string[] tipoDia, string[] baseP,
        string?[] prevSab, int[] proxDupla, Func<int, int, string?> fixo, out int custo)
    {
        var res = new Dictionary<int, string>[7];
        var melhorCusto = int.MaxValue; Dictionary<int, string>[]? melhor = null;

        void Dia(int d, int acum)
        {
            if (acum >= melhorCusto) return;
            if (d == 7) { melhorCusto = acum; melhor = res.Select(r => new Dictionary<int, string>(r)).ToArray(); return; }
            var w = trab[d];
            bool FechouOntem(int p) => d == 0 ? prevSab[p] == F : res[d - 1].TryGetValue(p, out var c) && c == F;
            if (tipoDia[d] == H) { res[d] = []; Dia(d + 1, acum); return; }
            if (tipoDia[d] is S or V)
            {
                if (w.Any(FechouOntem)) return;
                res[d] = w.ToDictionary(p => p, _ => tipoDia[d]);
                Dia(d + 1, acum); return;
            }
            var roles = new List<string> { A, F };
            while (roles.Count < w.Count) roles.Add(M);
            var vistos = new HashSet<string>();
            foreach (var perm in Permutar(roles))
            {
                var chave = string.Join(",", perm); if (!vistos.Add(chave)) continue;
                var ok = true; var c = 0;
                for (var i = 0; i < w.Count && ok; i++)
                {
                    var p = w[i]; var r = perm[i];
                    if (ComecaCedo(r) && FechouOntem(p)) ok = false;
                    if (d == 6 && r == F && proxDupla.Contains(p)) ok = false;
                    if (fixo(p, d) is { } fx && fx != X && fx != r) ok = false;
                    if (baseP[p] != "D" && baseP[p] != r) c += 3;
                }
                if (!ok) continue;
                res[d] = w.Select((p, i) => (p, perm[i])).ToDictionary(x => x.p, x => x.Item2);
                Dia(d + 1, acum + c);
            }
        }
        Dia(0, 0);
        custo = melhorCusto;
        return melhor;
    }

    private static IEnumerable<string[]> Permutar(List<string> itens)
    {
        if (itens.Count <= 1) { yield return [.. itens]; yield break; }
        for (var i = 0; i < itens.Count; i++)
        {
            var resto = new List<string>(itens); resto.RemoveAt(i);
            foreach (var p in Permutar(resto)) yield return [itens[i], .. p];
        }
    }

    private static IEnumerable<int[]> Combinar(int[] dias, int k)
    {
        if (k == 0) { yield return []; yield break; }
        for (var i = 0; i < dias.Length; i++)
            foreach (var r in Combinar(dias[(i + 1)..], k - 1)) yield return [dias[i], .. r];
    }
}
