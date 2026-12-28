using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sistema.Domain.Equipe.Entities;
using Sistema.Domain.Financeiro.Entities;
using Sistema.Infrastructure.Data;

namespace Sistema.API.Controllers.Equipe;

/// <summary>Pendências do RH (férias, experiência, rescisão) e registro de férias.</summary>
[ApiController]
[Route("api/rh")]
[Authorize(Roles = "Administrador,Gerente")]
public class RhController(SistemaDbContext db) : ControllerBase
{
    private static DateTime Hoje => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,
        TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")).Date;

    public static bool EhSocio(string? cargo)
    {
        var c = (cargo ?? "").ToLowerInvariant();
        return c.Contains("sócio") || c.Contains("socio") || c.Contains("proprietár") || c.Contains("proprietar")
            || c.Contains("pró-labore") || c.Contains("pro-labore");
    }

    public record Pendencia(string Tipo, string Nivel, Guid UsuarioId, string Nome, string? Loja, string Titulo,
        string Detalhe, string? Prazo, int? DiasRestantes, object? Extra);

    /// <summary>Calcula as pendências (usado pelo painel e pelo sininho).</summary>
    public static async Task<List<Pendencia>> Calcular(SistemaDbContext db, Guid empresaId, CancellationToken ct)
    {
        var hoje = Hoje;
        var lojas = await db.LocaisEstoque.AsNoTracking().Where(l => l.EmpresaId == empresaId)
            .ToDictionaryAsync(l => l.Id, l => l.Nome, ct);
        string? NomeLoja(Guid? id) => id is Guid g && lojas.TryGetValue(g, out var n) ? n : null;
        var lista = new List<Pendencia>();

        var ativos = await db.Usuarios.AsNoTracking()
            .Where(u => u.EmpresaId == empresaId && u.Ativo && u.Salario != null && u.Salario > 0)
            .Select(u => new { u.Id, u.Nome, u.Cargo, u.LocalEstoqueId, u.DataAdmissao }).ToListAsync(ct);
        var clt = ativos.Where(a => !EhSocio(a.Cargo)).ToList();
        var ids = clt.Select(c => c.Id).ToList();
        var ferias = await db.FeriasColaborador.AsNoTracking()
            .Where(f => f.EmpresaId == empresaId && ids.Contains(f.UsuarioId)).ToListAsync(ct);

        foreach (var c in clt)
        {
            if (c.DataAdmissao is null)
            {
                lista.Add(new("cadastro", "atencao", c.Id, c.Nome, NomeLoja(c.LocalEstoqueId), "Sem data de admissão",
                    "Cadastre a data de admissão para o sistema controlar experiência e férias.", null, null, null));
                continue;
            }
            var adm = c.DataAdmissao.Value.Date;

            // ── Contrato de experiência (45 + 45) ──
            foreach (var (marco, rotulo) in new[] { (adm.AddDays(44), "1º período (45 dias)"), (adm.AddDays(89), "fim da experiência (90 dias)") })
            {
                var d = (marco - hoje).Days;
                if (d is >= 0 and <= 15)
                    lista.Add(new("experiencia", d <= 5 ? "urgente" : "atencao", c.Id, c.Nome, NomeLoja(c.LocalEstoqueId),
                        $"Experiência: {rotulo} em {marco:dd/MM}",
                        marco == adm.AddDays(44)
                            ? "Decida até esse dia: prorrogar por mais 45 dias ou encerrar. Sem decisão, segue para o 2º período."
                            : "Decida até esse dia: efetivar ou encerrar. Se passar sem desligar, vira contrato por prazo indeterminado.",
                        marco.ToString("yyyy-MM-dd"), d, null));
            }

            // ── Férias: períodos aquisitivos completos ainda não totalmente concedidos ──
            for (var k = 0; ; k++)
            {
                var aqIni = adm.AddYears(k);
                var aqFim = adm.AddYears(k + 1).AddDays(-1);
                if (aqFim >= hoje) break;
                var limite = adm.AddYears(k + 2).AddDays(-1);   // fim do período concessivo
                var usados = ferias.Where(f => f.UsuarioId == c.Id && f.AquisitivoInicio == aqIni).Sum(f => f.Dias + f.Abono);
                var faltam = 30 - usados;
                if (faltam <= 0) continue;
                var ultimoInicio = limite.AddDays(-faltam + 1);   // último dia para COMEÇAR e terminar dentro do prazo
                var d = (ultimoInicio - hoje).Days;
                var nivel = limite < hoje ? "vencida" : d <= 60 ? "urgente" : "atencao";
                var titulo = limite < hoje ? $"Férias VENCIDAS ({faltam} dias) — pagamento em dobro"
                    : $"Férias a conceder: {faltam} dias";
                var det = limite < hoje
                    ? $"Período {aqIni:dd/MM/yyyy}–{aqFim:dd/MM/yyyy}: o prazo para conceder terminou em {limite:dd/MM/yyyy}. Os dias não concedidos são pagos em dobro (art. 137 CLT). Conceda o quanto antes e fale com o contador."
                    : $"Período {aqIni:dd/MM/yyyy}–{aqFim:dd/MM/yyyy}. Precisa começar até {ultimoInicio:dd/MM/yyyy} (prazo final {limite:dd/MM/yyyy}). Avise a colaboradora com 30 dias de antecedência.";
                if (nivel != "atencao" || d <= 120)
                    lista.Add(new("ferias", nivel, c.Id, c.Nome, NomeLoja(c.LocalEstoqueId), titulo, det,
                        ultimoInicio.ToString("yyyy-MM-dd"), d, new { aquisitivoInicio = aqIni.ToString("yyyy-MM-dd"), faltam }));
            }
        }

        // ── Rescisão: contas de rescisão em aberto (prazo de 10 dias) ──
        var resc = await db.LancamentosFinanceiros.AsNoTracking()
            .Where(l => l.EmpresaId == empresaId && l.Tipo == TipoLancamento.ContaPagar && l.Descricao.StartsWith("Rescisão")
                && (l.Status == StatusLancamento.EmAberto || l.Status == StatusLancamento.PagoParcialmente))
            .Select(l => new { l.ColaboradorId, l.Descricao, l.DataVencimento, l.ValorOriginal, l.LocalEstoqueId }).ToListAsync(ct);
        foreach (var r in resc)
        {
            var d = (r.DataVencimento.Date - hoje).Days;
            lista.Add(new("rescisao", d < 0 ? "vencida" : d <= 3 ? "urgente" : "atencao", r.ColaboradorId ?? Guid.Empty,
                r.Descricao.Replace("Rescisão (previsão) — ", "").Replace("Rescisão — ", ""), NomeLoja(r.LocalEstoqueId),
                d < 0 ? "Rescisão ATRASADA" : $"Pagar rescisão até {r.DataVencimento:dd/MM}",
                $"R$ {r.ValorOriginal:N2}. Prazo legal de 10 dias após o último dia (art. 477) — atraso gera multa de 1 salário. Checklist: aviso/pedido assinado, exame demissional, baixa no eSocial/CTPS digital, guia do FGTS.",
                r.DataVencimento.ToString("yyyy-MM-dd"), d, null));
        }

        // ── Desligada recentemente sem rescisão lançada ──
        var desde = DateTime.UtcNow.AddDays(-20);
        var inativos = await db.Usuarios.AsNoTracking()
            .Where(u => u.EmpresaId == empresaId && !u.Ativo && u.Salario != null && u.Salario > 0
                && u.AtualizadoEm != null && u.AtualizadoEm >= desde)
            .Select(u => new { u.Id, u.Nome, u.Cargo, u.LocalEstoqueId, u.AtualizadoEm }).ToListAsync(ct);
        foreach (var u in inativos.Where(x => !EhSocio(x.Cargo)))
        {
            var temResc = await db.LancamentosFinanceiros.AsNoTracking()
                .AnyAsync(l => l.EmpresaId == empresaId && (l.ColaboradorId == u.Id || l.Descricao.Contains(u.Nome)) && l.Descricao.StartsWith("Rescisão")
                    && l.Status != StatusLancamento.Cancelado, ct);
            if (temResc) continue;
            var prazo = u.AtualizadoEm!.Value.Date.AddDays(10);
            var d = (prazo - hoje).Days;
            lista.Add(new("rescisao", d < 0 ? "vencida" : "urgente", u.Id, u.Nome, NomeLoja(u.LocalEstoqueId),
                "Desativada sem rescisão lançada",
                $"O cadastro foi desativado em {u.AtualizadoEm.Value.AddHours(-3):dd/MM}. Se ela foi desligada, clique em Lançar rescisão e informe o valor do contador — o prazo é de 10 dias após o último dia trabalhado.",
                prazo.ToString("yyyy-MM-dd"), d, null));
        }

        // ── Exames (ASO) e treinamentos: vencidos/vencendo; admissional ausente para admitidas recentes ──
        var regs = await db.RegistrosRh.AsNoTracking()
            .Where(r => r.EmpresaId == empresaId && ids.Contains(r.UsuarioId) && (r.Tipo == "ASO" || r.Tipo == "Treinamento"))
            .Select(r => new { r.UsuarioId, r.Tipo, r.Subtipo, r.Data, r.Validade }).ToListAsync(ct);
        foreach (var c in clt)
        {
            var loja = NomeLoja(c.LocalEstoqueId);
            var asos = regs.Where(r => r.UsuarioId == c.Id && r.Tipo == "ASO").ToList();
            if (c.DataAdmissao is DateTime adm2 && adm2.Date >= new DateTime(2026, 12, 1) && !asos.Any(a => a.Subtipo.StartsWith("Admissional")))
                lista.Add(new("aso", "urgente", c.Id, c.Nome, loja, "Sem ASO admissional registrado",
                    "O exame admissional precisa ser feito ANTES do início do trabalho (NR-7). Registre na Pasta da colaboradora.",
                    null, null, null));
            // o ASO mais recente define o próximo periódico
            var ult = asos.Where(a => a.Validade != null).OrderByDescending(a => a.Data).FirstOrDefault();
            if (ult?.Validade is DateTime v)
            {
                var d = (v - hoje).Days;
                if (d <= 30)
                    lista.Add(new("aso", d < 0 ? "vencida" : "urgente", c.Id, c.Nome, loja,
                        d < 0 ? $"ASO vencido em {v:dd/MM/yyyy}" : $"ASO periódico vence em {v:dd/MM}",
                        "Agende o exame periódico na clínica e registre o novo ASO na Pasta da colaboradora.", v.ToString("yyyy-MM-dd"), d, null));
            }
            foreach (var t in regs.Where(r => r.UsuarioId == c.Id && r.Tipo == "Treinamento" && r.Validade != null)
                         .GroupBy(r => r.Subtipo).Select(g => g.OrderByDescending(x => x.Data).First()))
            {
                var d = (t.Validade!.Value - hoje).Days;
                if (d <= 30)
                    lista.Add(new("treinamento", d < 0 ? "vencida" : "atencao", c.Id, c.Nome, loja,
                        d < 0 ? $"Treinamento vencido: {t.Subtipo}" : $"Treinamento vence em {t.Validade:dd/MM}: {t.Subtipo}",
                        "Programe a reciclagem e registre na Pasta da colaboradora.", t.Validade?.ToString("yyyy-MM-dd"), d, null));
            }
        }

        // ── Aniversário e tempo de casa (próximos 7 dias) — só informativo ──
        var nasc = await db.FichasColaborador.AsNoTracking()
            .Where(f => f.EmpresaId == empresaId && ids.Contains(f.UsuarioId) && f.DataNascimento != null)
            .ToDictionaryAsync(f => f.UsuarioId, f => f.DataNascimento!.Value, ct);
        static DateTime? Proximo(DateTime data, DateTime h)
        {
            if (data.Month == 2 && data.Day == 29) data = data.AddDays(-1);
            var x = new DateTime(h.Year, data.Month, data.Day);
            return x < h ? x.AddYears(1) : x;
        }
        foreach (var c in clt)
        {
            if (nasc.TryGetValue(c.Id, out var dn) && Proximo(dn, hoje) is DateTime an && (an - hoje).Days <= 7)
                lista.Add(new("aniversario", "info", c.Id, c.Nome, NomeLoja(c.LocalEstoqueId),
                    (an - hoje).Days == 0 ? "🎂 Aniversário HOJE" : $"🎂 Aniversário em {an:dd/MM}",
                    $"Faz {an.Year - dn.Year} anos.", an.ToString("yyyy-MM-dd"), (an - hoje).Days, null));
            if (c.DataAdmissao is DateTime da && da.Date < hoje.AddMonths(-11) && Proximo(da, hoje) is DateTime tc && (tc - hoje).Days <= 7)
            {
                var anos = tc.Year - da.Year;
                if (anos >= 1)
                    lista.Add(new("tempo-casa", "info", c.Id, c.Nome, NomeLoja(c.LocalEstoqueId),
                        (tc - hoje).Days == 0 ? $"🎉 {anos} ano(s) de casa HOJE" : $"🎉 {anos} ano(s) de casa em {tc:dd/MM}",
                        "Um reconhecimento simples (mensagem, cartão) faz diferença.", tc.ToString("yyyy-MM-dd"), (tc - hoje).Days, null));
            }
        }

        // ── Documentos da empresa (PGR, PCMSO…) vencendo ──
        var docs = await db.DocumentosEmpresa.AsNoTracking().Where(d => d.EmpresaId == empresaId && d.Validade != null).ToListAsync(ct);
        foreach (var g in docs.GroupBy(d => d.Tipo))
        {
            var ult = g.OrderByDescending(d => d.Validade).First();
            var d = (ult.Validade!.Value - hoje).Days;
            if (d <= 45)
                lista.Add(new("documento", d < 0 ? "vencida" : "urgente", Guid.Empty, ult.Titulo, null,
                    d < 0 ? $"{ult.Tipo} vencido em {ult.Validade:dd/MM/yyyy}" : $"{ult.Tipo} vence em {ult.Validade:dd/MM/yyyy}",
                    "Peça a renovação à clínica/responsável e anexe o novo documento em RH → Documentos da Empresa.",
                    ult.Validade?.ToString("yyyy-MM-dd"), d, null));
        }
        foreach (var t in new[] { "PGR", "PCMSO" })
            if (!docs.Any(x => x.Tipo == t) && !await db.DocumentosEmpresa.AnyAsync(x => x.EmpresaId == empresaId && x.Tipo == t, ct))
                lista.Add(new("documento", "atencao", Guid.Empty, t, null, $"{t} não cadastrado",
                    t == "PGR" ? "Programa de Gerenciamento de Riscos (NR-1) — obrigatório. Peça à clínica de medicina do trabalho e anexe."
                               : "Programa de Controle Médico (NR-7) — obrigatório; define a periodicidade dos exames. Peça à clínica e anexe.",
                    null, null, null));

        // ── Regulamento interno sem assinatura (se houver regulamento cadastrado) ──
        if (await db.DocumentosEmpresa.AnyAsync(x => x.EmpresaId == empresaId && x.Tipo == "Regulamento", ct))
        {
            var assinaram = await db.RegistrosRh.AsNoTracking()
                .Where(r => r.EmpresaId == empresaId && r.Tipo == "Documento" && r.Subtipo == "Regulamento interno")
                .Select(r => r.UsuarioId).Distinct().ToListAsync(ct);
            foreach (var c in clt.Where(c => !assinaram.Contains(c.Id)))
                lista.Add(new("regulamento", "atencao", c.Id, c.Nome, NomeLoja(c.LocalEstoqueId), "Regulamento interno não assinado",
                    "Imprima o regulamento (RH → Documentos da Empresa), colha a assinatura e marque como assinado.", null, null, null));
        }

        // ── Avaliação de experiência a fazer (marco nos próximos 10 dias ou já passou há até 5, sem avaliação) ──
        var avals = await db.FormulariosRh.AsNoTracking().Where(f => f.EmpresaId == empresaId && f.Tipo == "Experiencia")
            .Select(f => new { f.UsuarioId, f.Referencia }).ToListAsync(ct);
        foreach (var c in clt.Where(c => c.DataAdmissao != null))
            foreach (var (ref_, dias) in new[] { ("45", 44), ("90", 89) })
            {
                var marco = c.DataAdmissao!.Value.Date.AddDays(dias);
                var d = (marco - hoje).Days;
                if (d is >= -5 and <= 10 && !avals.Any(a => a.UsuarioId == c.Id && a.Referencia == ref_))
                    lista.Add(new("avaliacao", d <= 3 ? "urgente" : "atencao", c.Id, c.Nome, NomeLoja(c.LocalEstoqueId),
                        $"Avaliar experiência ({ref_} dias) até {marco:dd/MM}",
                        "Preencha a avaliação (RH → Avaliações e Pesquisas) para registrar a decisão: prorrogar, efetivar ou encerrar.",
                        marco.ToString("yyyy-MM-dd"), d, new { referencia = ref_ }));
            }

        // ── Ponto: ajustes pedidos pela colaboradora aguardando o gestor; espelho contestado ──
        var ajPend = await (from a in db.AjustesPonto.AsNoTracking()
                            join u in db.Usuarios.AsNoTracking() on a.UsuarioId equals u.Id
                            where a.EmpresaId == empresaId && a.Status == "Pendente" && a.SolicitadoPor == "Colaboradora"
                            select new { a.UsuarioId, u.Nome, u.LocalEstoqueId, a.Data }).ToListAsync(ct);
        foreach (var g in ajPend.GroupBy(x => x.UsuarioId))
            lista.Add(new("ponto", "urgente", g.Key, g.First().Nome, NomeLoja(g.First().LocalEstoqueId),
                $"{g.Count()} ajuste(s) de ponto para aprovar", "Ela pediu inclusão de marcação esquecida. Confira em RH → Ponto → Ajustes.",
                null, null, null));
        var desde45 = DateTime.UtcNow.AddDays(-45);
        var contest = await (from e in db.EspelhosPontoAceite.AsNoTracking()
                             join u in db.Usuarios.AsNoTracking() on e.UsuarioId equals u.Id
                             where e.EmpresaId == empresaId && !e.Concordou && e.CriadoEm >= desde45
                             select new { e.UsuarioId, u.Nome, u.LocalEstoqueId, e.Ano, e.Mes, e.Comentario }).ToListAsync(ct);
        foreach (var e in contest)
            lista.Add(new("ponto", "urgente", e.UsuarioId, e.Nome, NomeLoja(e.LocalEstoqueId), $"Contestou o espelho de {e.Mes:00}/{e.Ano}",
                $"\"{e.Comentario}\" — converse com ela e, se for o caso, lance o ajuste.", null, null, null));

        // ── Advertência escrita/suspensão sem via assinada anexada ──
        var desde60 = hoje.AddDays(-60);
        var advs = await (from a in db.Advertencias.AsNoTracking()
                          join u in db.Usuarios.AsNoTracking() on a.UsuarioId equals u.Id
                          where a.EmpresaId == empresaId && a.Tipo != "Verbal" && a.ArquivoAssinado == null && !a.RecusouAssinar
                              && a.Data >= desde60 && a.Data <= hoje.AddDays(-1)
                          select new { a.UsuarioId, u.Nome, u.LocalEstoqueId, a.Data, a.Tipo }).ToListAsync(ct);
        foreach (var a in advs)
            lista.Add(new("advertencia", "atencao", a.UsuarioId, a.Nome, NomeLoja(a.LocalEstoqueId),
                $"{(a.Tipo == "Suspensao" ? "Suspensão" : "Advertência")} de {a.Data:dd/MM} sem via assinada",
                "Anexe a via assinada pela colaboradora. Se ela se recusou a assinar, marque \"recusou assinar\" e colha a assinatura de 2 testemunhas.",
                null, null, null));

        // ── 13º salário: parcelas ainda não lançadas perto do prazo (30/11 e 20/12) ──
        if (hoje.Month >= 11)
        {
            var desc = await db.LancamentosFinanceiros.AsNoTracking()
                .Where(l => l.EmpresaId == empresaId && (l.Descricao.StartsWith("13º salário") || l.Descricao.Contains("13º SAL")) && l.Status != StatusLancamento.Cancelado && l.DataVencimento.Year == hoje.Year)
                .Select(l => l.Descricao).ToListAsync(ct);
            var desc2 = desc.Select(d => d.ToUpperInvariant()).ToList();
            foreach (var (parc, prazo) in new[] { (1, new DateTime(hoje.Year, 11, 30)), (2, new DateTime(hoje.Year, 12, 20)) })
            {
                if (clt.Count == 0) continue;
                if (parc == 1 && (hoje > prazo || desc2.Any(d => d.Contains("ADIANT") || d.Contains("1ª")))) continue;   // passou: vai tudo na 2ª
                if (parc == 2 && desc2.Any(d => d.Contains("2ª"))) continue;
                var d = (prazo - hoje).Days;
                if (d > 25) continue;
                lista.Add(new("13", d < 0 ? "vencida" : "urgente", Guid.Empty, "13º salário", null,
                    d < 0 ? $"13º — {parc}ª parcela ATRASADA (prazo {prazo:dd/MM})" : $"13º — pagar a {parc}ª parcela até {prazo:dd/MM}",
                    "Confira os valores e lance em Contas a Pagar em RH → 13º salário. Atraso gera multa por empregada.", prazo.ToString("yyyy-MM-dd"), d, null));
            }
        }

        // ── Pedidos de férias aguardando o gestor ──
        var pedFer = await (from pf in db.PedidosFerias.AsNoTracking()
                            join u in db.Usuarios.AsNoTracking() on pf.UsuarioId equals u.Id
                            where pf.EmpresaId == empresaId && pf.Status == "Pendente"
                            select new { pf.UsuarioId, u.Nome, u.LocalEstoqueId, pf.Inicio, pf.Dias }).ToListAsync(ct);
        foreach (var pf in pedFer)
            lista.Add(new("pedido-ferias", "urgente", pf.UsuarioId, pf.Nome, NomeLoja(pf.LocalEstoqueId),
                $"Pediu férias: {pf.Dias} dias a partir de {pf.Inicio:dd/MM}", "Responda em RH → Holerites, Comunicados e Férias → Pedidos de férias.",
                pf.Inicio.ToString("yyyy-MM-dd"), (pf.Inicio - hoje).Days, null));

        // ── Feriado trabalhado sem compensação definida ──
        foreach (var f in (await RhExtrasController.CalcularTrabalhados(db, empresaId, hoje.AddDays(-60), hoje.AddDays(-1), ct)).Where(f => f.Compensacao == null))
            lista.Add(new("feriado", "atencao", f.UsuarioId, f.Nome, NomeLoja(f.LocalEstoqueId), $"Trabalhou no feriado {f.Data:dd/MM} ({f.Feriado})",
                "Defina: pagar em dobro ou dar folga compensatória (de preferência na mesma semana). RH → Feriados.", null, null, null));

        // ── Desligamento: checklist aberto ou desativada sem checklist ──
        var cks = await (from c in db.ChecklistsDesligamento.AsNoTracking()
                         join u in db.Usuarios.AsNoTracking() on c.UsuarioId equals u.Id
                         where c.EmpresaId == empresaId && !c.Concluido
                         select new { c.UsuarioId, u.Nome, u.LocalEstoqueId, Ck = c }).ToListAsync(ct);
        foreach (var c in cks)
        {
            var paga = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, bool>>(c.Ck.ItensJson)?.GetValueOrDefault("rescisaoPaga") ?? false;
            if (paga)
            {
                lista.Add(new("desligamento", "atencao", c.UsuarioId, c.Nome, NomeLoja(c.LocalEstoqueId), $"Checklist de desligamento incompleto (saída {c.Ck.DataSaida:dd/MM})",
                    "Termine os itens em RH → Desligamentos (uniforme, acessos, eSocial, guias…).", null, null, null));
                continue;
            }
            var prazo = Sistema.Infrastructure.Equipe.DesligamentoService.Prazo(Sistema.Infrastructure.Equipe.DesligamentoService.InicioPrazo(c.Ck),
                await Sistema.Infrastructure.Equipe.DesligamentoService.Feriados(db, empresaId, c.LocalEstoqueId, ct));
            var d = (prazo - hoje).Days;
            lista.Add(new("desligamento", d < 0 ? "vencida" : d <= 3 ? "urgente" : "atencao", c.UsuarioId, c.Nome, NomeLoja(c.LocalEstoqueId),
                d < 0 ? $"Rescisão ATRASADA — venceu em {prazo:dd/MM}" : $"Pagar a rescisão até {prazo:dd/MM}",
                "Prazo de 10 dias, antecipado se cair em fim de semana ou feriado. Depois de pagar, marque em RH → Desligamentos.", prazo.ToString("yyyy-MM-dd"), d, null));
        }
        var comCk = await db.ChecklistsDesligamento.AsNoTracking().Where(c => c.EmpresaId == empresaId).Select(c => c.UsuarioId).ToListAsync(ct);
        var dispensadoDesde = DateTime.UtcNow.AddDays(-60);
        comCk.AddRange(await db.FichasColaborador.AsNoTracking().Where(f => f.EmpresaId == empresaId && f.ChecklistDispensadoEm >= dispensadoDesde).Select(f => f.UsuarioId).ToListAsync(ct));
        foreach (var u in inativos.Where(x => !EhSocio(x.Cargo) && !comCk.Contains(x.Id)))
            lista.Add(new("desligamento", "atencao", u.Id, u.Nome, NomeLoja(u.LocalEstoqueId), "Desligamento sem checklist",
                "Abra o checklist em RH → Desligamentos para não esquecer devolução de uniforme, acessos e guias.", null, null, null));

        // ── Acidente de trabalho sem CAT (prazo: 1º dia útil seguinte; óbito: imediato) ──
        var acs = await (from a in db.AcidentesTrabalho.AsNoTracking()
                         join u in db.Usuarios.AsNoTracking() on a.UsuarioId equals u.Id
                         where a.EmpresaId == empresaId && a.CatNumero == null
                         select new { a.UsuarioId, u.Nome, u.LocalEstoqueId, a.DataHora, a.Obito }).ToListAsync(ct);
        foreach (var a in acs)
        {
            var prazo = a.Obito ? a.DataHora.Date : RhUtil.ProximoDiaUtil(a.DataHora);
            var d = (prazo - hoje).Days;
            lista.Add(new("cat", d < 0 ? "vencida" : "urgente", a.UsuarioId, a.Nome, NomeLoja(a.LocalEstoqueId),
                d < 0 ? $"CAT ATRASADA — acidente de {a.DataHora:dd/MM}" : $"Emitir CAT até {prazo:dd/MM}",
                "A CAT é enviada pelo eSocial (S-2210) — peça ao contador e registre o número em RH → Acidentes de trabalho. Atraso gera multa.",
                prazo.ToString("yyyy-MM-dd"), d, null));
        }

        var ordem = new Dictionary<string, int> { ["vencida"] = 0, ["urgente"] = 1, ["atencao"] = 2, ["info"] = 3 };
        return lista.OrderBy(p => ordem.GetValueOrDefault(p.Nivel, 4)).ThenBy(p => p.DiasRestantes ?? 9999).ToList();
    }

    [HttpGet("pendencias")]
    public async Task<IActionResult> Pendencias([FromQuery] Guid empresaId, CancellationToken ct)
        => Ok(await Calcular(db, empresaId, ct));

    /// <summary>Situação de férias de todas as colaboradoras CLT ativas (períodos e férias registradas).</summary>
    [HttpGet("ferias")]
    public async Task<IActionResult> Ferias([FromQuery] Guid empresaId, CancellationToken ct)
    {
        var hoje = Hoje;
        var lojas = await db.LocaisEstoque.AsNoTracking().Where(l => l.EmpresaId == empresaId).ToDictionaryAsync(l => l.Id, l => l.Nome, ct);
        var ativos = (await db.Usuarios.AsNoTracking()
            .Where(u => u.EmpresaId == empresaId && u.Ativo && u.Salario != null && u.Salario > 0 && u.DataAdmissao != null)
            .OrderBy(u => u.Nome)
            .Select(u => new { u.Id, u.Nome, u.Cargo, u.LocalEstoqueId, u.DataAdmissao }).ToListAsync(ct))
            .Where(u => !EhSocio(u.Cargo)).ToList();
        var ids = ativos.Select(a => a.Id).ToList();
        var regs = await db.FeriasColaborador.AsNoTracking().Where(f => f.EmpresaId == empresaId && ids.Contains(f.UsuarioId))
            .OrderBy(f => f.Inicio).ToListAsync(ct);
        return Ok(ativos.Select(a =>
        {
            var adm = a.DataAdmissao!.Value.Date;
            var periodos = new List<object>();
            for (var k = 0; adm.AddYears(k) <= hoje; k++)
            {
                var ini = adm.AddYears(k); var fim = adm.AddYears(k + 1).AddDays(-1);
                var usados = regs.Where(f => f.UsuarioId == a.Id && f.AquisitivoInicio == ini).Sum(f => f.Dias + f.Abono);
                periodos.Add(new { inicio = ini.ToString("yyyy-MM-dd"), fim = fim.ToString("yyyy-MM-dd"),
                    limite = adm.AddYears(k + 2).AddDays(-1).ToString("yyyy-MM-dd"), completo = fim < hoje, usados });
            }
            return new
            {
                a.Id, a.Nome, loja = a.LocalEstoqueId is Guid g && lojas.TryGetValue(g, out var n) ? n : null,
                admissao = adm.ToString("yyyy-MM-dd"), periodos,
                registros = regs.Where(f => f.UsuarioId == a.Id).Select(f => new { f.Id, aquisitivoInicio = f.AquisitivoInicio.ToString("yyyy-MM-dd"),
                    inicio = f.Inicio.ToString("yyyy-MM-dd"), fim = f.Inicio.AddDays(f.Dias - 1).ToString("yyyy-MM-dd"), f.Dias, f.Abono, f.Observacao })
            };
        }));
    }

    public record FeriasReq(Guid EmpresaId, Guid UsuarioId, DateTime AquisitivoInicio, DateTime Inicio, int Dias, int Abono,
        string? Observacao, bool MarcarEscala);

    /// <summary>Registra férias (e marca os dias como "Férias" na escala da loja da colaboradora).</summary>
    [HttpPost("ferias")]
    public async Task<IActionResult> RegistrarFerias([FromBody] FeriasReq r, CancellationToken ct)
    {
        if (r.Dias < 5 && r.Dias != 0) return BadRequest(new { mensagem = "Cada período de férias precisa ter pelo menos 5 dias (art. 134 CLT)." });
        if (r.Abono is < 0 or > 10) return BadRequest(new { mensagem = "O abono (dias vendidos) vai de 0 a 10." });
        var u = await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(x => x.Id == r.UsuarioId && x.EmpresaId == r.EmpresaId, ct);
        if (u is null) return NotFound();
        var usados = await db.FeriasColaborador.Where(f => f.UsuarioId == r.UsuarioId && f.AquisitivoInicio == r.AquisitivoInicio.Date)
            .SumAsync(f => f.Dias + f.Abono, ct);
        if (usados + r.Dias + r.Abono > 30) return BadRequest(new { mensagem = $"Esse período aquisitivo só tem {30 - usados} dia(s) disponível(is)." });
        db.FeriasColaborador.Add(FeriasColaborador.Criar(r.EmpresaId, r.UsuarioId, r.AquisitivoInicio, r.Inicio, r.Dias, r.Abono,
            string.IsNullOrWhiteSpace(r.Observacao) ? null : r.Observacao.Trim()));

        var marcados = 0;
        if (r.MarcarEscala && r.Dias > 0 && u.LocalEstoqueId is Guid loja)
        {
            var ini = r.Inicio.Date; var fim = ini.AddDays(r.Dias - 1);
            var existentes = await db.EscalasDia.Where(e => e.EmpresaId == r.EmpresaId && e.UsuarioId == r.UsuarioId
                && e.Data >= ini && e.Data <= fim).ToListAsync(ct);
            for (var d = ini; d <= fim; d = d.AddDays(1))
            {
                var e = existentes.FirstOrDefault(x => x.Data == d);
                if (e is null) db.EscalasDia.Add(EscalaDia.Criar(r.EmpresaId, loja, r.UsuarioId, d, "Ferias", null, null));
                else if (e.Tipo is not ("Atestado" or "Falta")) e.Atualizar(loja, "Ferias", null, null);
                marcados++;
            }
        }
        await db.SaveChangesAsync(ct);
        return Ok(new { marcados });
    }

    [HttpDelete("ferias/{id:guid}")]
    public async Task<IActionResult> ExcluirFerias(Guid id, CancellationToken ct)
    {
        var f = await db.FeriasColaborador.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (f is null) return NoContent();
        // desfaz a marcação de férias na escala (dias ficam vazios para o gestor reprogramar)
        var fim = f.Inicio.AddDays(Math.Max(f.Dias, 1) - 1);
        var dias = await db.EscalasDia.Where(e => e.EmpresaId == f.EmpresaId && e.UsuarioId == f.UsuarioId
            && e.Data >= f.Inicio && e.Data <= fim && e.Tipo == "Ferias").ToListAsync(ct);
        db.EscalasDia.RemoveRange(dias);
        db.FeriasColaborador.Remove(f);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
