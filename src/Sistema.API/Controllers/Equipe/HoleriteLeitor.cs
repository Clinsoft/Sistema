using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PdfPigDocument = UglyToad.PdfPig.PdfDocument;

namespace Sistema.API.Controllers.Equipe;

/// <summary>
/// Lê o PDF de holerites do contador (todas as funcionárias juntas). Usa o texto do PDF quando existe; se a página for
/// imagem ("Microsoft Print to PDF"), usa OCR local (pdftoppm + tesseract no próprio servidor — nada sai para fora).
/// </summary>
public static class HoleriteLeitor
{
    public record Pagina(int Numero, string Texto, bool Ocr);
    public record Dados(string Tipo, int? Ano, int? Mes, decimal? Vencimentos, decimal? Descontos, decimal? Liquido, bool Confiavel);

    public const int MaxPaginas = 40;
    private static readonly string[] Meses =
        ["JANEIRO", "FEVEREIRO", "MARCO", "ABRIL", "MAIO", "JUNHO", "JULHO", "AGOSTO", "SETEMBRO", "OUTUBRO", "NOVEMBRO", "DEZEMBRO"];

    /// <summary>Maiúsculas, sem acento nem pontuação; º/ª viram O/A (FormKD), então "13º 2ª" = "13O 2A".</summary>
    public static string Normalizar(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in s.Normalize(NormalizationForm.FormKD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c) : ' ');
        }
        return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
    }

    /// <summary>Índice do nome que aparece na página; -1 se nenhum (ou se ficar em dúvida entre dois).</summary>
    public static int AcharNome(string texto, IReadOnlyList<string> nomes)
    {
        var t = $" {Normalizar(texto)} ";
        var exato = nomes.Select((n, i) => (n: Normalizar(n), i)).Where(x => x.n.Length > 5 && t.Contains($" {x.n} "))
            .OrderByDescending(x => x.n.Length).ToList();
        if (exato.Count > 0)
            return exato.Count > 1 && !exato[0].n.Contains(exato[1].n) ? -1 : exato[0].i;

        // OCR pode errar uma letra: compara palavra a palavra dentro de cada linha
        var linhas = texto.Split('\n').Select(l => Normalizar(l).Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToList();
        var notas = nomes.Select((n, i) =>
        {
            var p = Normalizar(n).Split(' ').Where(x => x.Length > 2).ToArray();
            var nota = p.Length < 2 ? 0 : linhas.Max(l => p.Count(x => l.Any(y => Parecido(x, y))) / (double)p.Length);
            return (nota, i);
        }).OrderByDescending(x => x.nota).ToList();
        return notas.Count > 0 && notas[0].nota >= 0.8 && (notas.Count == 1 || notas[0].nota > notas[1].nota) ? notas[0].i : -1;
    }

    private static bool Parecido(string a, string b)
    {
        if (a == b) return true;
        if (a.Length < 4 || Math.Abs(a.Length - b.Length) > 1) return false;
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) d[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
            for (var j = 1; j <= b.Length; j++)
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
        return d[a.Length, b.Length] <= 1;
    }

    private static readonly Regex Dinheiro = new(@"(?<![\d.,])\d{1,3}(?:\.?\d{3})*,\d{2}(?!\d)", RegexOptions.Compiled);
    private static List<decimal> Valores(string l) => Dinheiro.Matches(l)
        .Select(m => decimal.Parse(m.Value.Replace(".", "").Replace(',', '.'), CultureInfo.InvariantCulture)).ToList();

    public static Dados Interpretar(string texto)
    {
        var linhas = texto.Split('\n');
        // Cabeçalho = antes da tabela de verbas (na tabela há "ADIANTAMENTO 13 SALARIO", que confundiria o tipo)
        var fimCab = Array.FindIndex(linhas, l => Regex.IsMatch(Normalizar(l), @"\bDESCRICAO\b|\bVENCIMENTOS\b") || Valores(l).Count > 0);
        var cab = Normalizar(string.Join(' ', fimCab > 0 ? linhas.Take(fimCab) : linhas.Take(6)));

        var e13 = Regex.IsMatch(cab, @"\b13( ?[O0A])?\b|\bDECIMO\b");
        var tipo = e13 ? (cab.Contains("ADIANT") || Regex.IsMatch(cab, @"\b(1 ?A?|PRIMEIRA) PARC") ? "13º 1ª parcela" : "13º 2ª parcela")
            : cab.Contains("FERIAS") ? "Férias" : cab.Contains("RESCIS") ? "Rescisão" : cab.Contains("ADIANT") ? "Adiantamento" : "Mensal";

        int? ano = null, mes = null;
        var mm = Regex.Match(Normalizar(texto), $@"\b({string.Join('|', Meses)}) (?:DE )?(20\d\d)\b");
        if (mm.Success) { mes = Array.IndexOf(Meses, mm.Groups[1].Value) + 1; ano = int.Parse(mm.Groups[2].Value); }

        // Totais: a linha logo após "Total de Vencimentos / Total de Descontos". A página costuma ter 2 vias.
        var pares = new List<(decimal V, decimal D)>();
        for (var i = 0; i < linhas.Length; i++)
        {
            var n = Normalizar(linhas[i]);
            if (!n.Contains("TOTAL DE VENC") && !n.Contains("TOTAL DE PROV")) continue;
            for (var j = i; j < Math.Min(linhas.Length, i + 4); j++)
            {
                if (j > i && Normalizar(linhas[j]).StartsWith("SALARIO BASE")) break;
                var v = Valores(linhas[j]);
                if (v.Count >= 2) { pares.Add((v[0], v[1])); break; }
            }
        }
        // Líquido impresso, quando legível
        var impresso = linhas.Where(l => Normalizar(l).Contains("LIQUIDO")).SelectMany(Valores).ToList();

        if (pares.Count == 0)
            return new(tipo, ano, mes, null, null, impresso.Count > 0 ? impresso[0] : null, false);
        var (venc, desc) = pares[0];
        var liq = venc - desc;
        if (liq < 0) return new(tipo, ano, mes, venc, desc, null, false);
        var ok = pares.Distinct().Count() == 1 && (pares.Count >= 2 || impresso.Contains(liq)) && (impresso.Count == 0 || impresso.All(x => x == liq));
        return new(tipo, ano, mes, venc, desc, liq, ok);
    }

    public static async Task<List<Pagina>> LerPaginas(byte[] pdf, CancellationToken ct)
    {
        var textos = new List<string>();
        using (var doc = PdfPigDocument.Open(pdf))
        {
            if (doc.NumberOfPages > MaxPaginas) throw new InvalidOperationException($"O PDF tem {doc.NumberOfPages} páginas; o limite é {MaxPaginas}.");
            foreach (var p in doc.GetPages())
                textos.Add(string.Join('\n', p.GetWords().GroupBy(w => Math.Round(w.BoundingBox.Bottom / 4)).OrderByDescending(g => g.Key)
                    .Select(g => string.Join(' ', g.OrderBy(w => w.BoundingBox.Left).Select(w => w.Text)))));
        }
        if (textos.All(t => t.Length > 80)) return textos.Select((t, i) => new Pagina(i + 1, t, false)).ToList();

        var dir = Directory.CreateTempSubdirectory("holerite-").FullName;
        try
        {
            var arq = Path.Combine(dir, "e.pdf");
            await File.WriteAllBytesAsync(arq, pdf, ct);
            var saida = new Pagina[textos.Count];
            await Parallel.ForEachAsync(Enumerable.Range(0, textos.Count), new ParallelOptions { MaxDegreeOfParallelism = 2, CancellationToken = ct }, async (i, c) =>
            {
                if (textos[i].Length > 80) { saida[i] = new(i + 1, textos[i], false); return; }
                var b = Path.Combine(dir, $"p{i + 1}");
                await Rodar("pdftoppm", ["-r", "200", "-gray", "-png", "-singlefile", "-f", $"{i + 1}", "-l", $"{i + 1}", arq, b], c);
                saida[i] = new(i + 1, await Rodar("tesseract", [b + ".png", "stdout", "-l", "por", "--psm", "6"], c), true);
            });
            return [.. saida];
        }
        finally { try { Directory.Delete(dir, true); } catch { /* ignora */ } }
    }

    private static async Task<string> Rodar(string prog, string[] args, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(prog) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, StandardOutputEncoding = Encoding.UTF8 };
        foreach (var a in args) psi.ArgumentList.Add(a);
        psi.Environment["OMP_THREAD_LIMIT"] = "1";
        using var t = CancellationTokenSource.CreateLinkedTokenSource(ct); t.CancelAfter(TimeSpan.FromSeconds(40));
        Process p;
        try { p = Process.Start(psi)!; }
        catch (System.ComponentModel.Win32Exception) { throw new InvalidOperationException("O leitor de imagem não está instalado no servidor."); }
        using (p)
        {
            try
            {
                var o = p.StandardOutput.ReadToEndAsync(t.Token); var e = p.StandardError.ReadToEndAsync(t.Token);
                await p.WaitForExitAsync(t.Token);
                if (p.ExitCode != 0) throw new InvalidOperationException("Não consegui ler a imagem do PDF.");
                await e; return await o;
            }
            catch (OperationCanceledException) { try { p.Kill(true); } catch { /* já saiu */ } throw; }
        }
    }
}
