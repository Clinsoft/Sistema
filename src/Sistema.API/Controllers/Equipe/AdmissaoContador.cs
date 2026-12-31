using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sistema.Domain.Cadastros.Entities;
using Sistema.Domain.Equipe.Entities;
using Sistema.Domain.Estoque.Entities;
using Sistema.Infrastructure.Data;

namespace Sistema.API.Controllers.Equipe;

/// <summary>Ficha cadastral (dados p/ o eSocial) e declaração de vale-transporte do processo de admissão.</summary>
public static class AdmissaoFicha
{
    private static readonly CultureInfo Br = new("pt-BR");
    private static string E(string? s) => WebUtility.HtmlEncode(s ?? "");
    private static string Cpf(string c) => c.Length == 11 ? $"{c[..3]}.{c[3..6]}.{c[6..9]}-{c[9..]}" : c;
    private static string Cnpj(string c) { c = new string(c.Where(char.IsDigit).ToArray()); return c.Length == 14 ? $"{c[..2]}.{c[2..5]}.{c[5..8]}/{c[8..12]}-{c[12..]}" : c; }
    private static string Razao(Empresa emp) => emp.RazaoSocial.Replace("COGRANEL", "ECOGRANEL").Replace("EECOGRANEL", "ECOGRANEL");

    public static Dictionary<string, JsonElement> Dados(AdmissaoProcesso p)
    {
        try { if (!string.IsNullOrWhiteSpace(p.DadosJson)) return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(p.DadosJson) ?? new(); } catch { }
        return new();
    }

    private static string Data(string? iso) => DateTime.TryParse(iso, out var d) ? d.ToString("dd/MM/yyyy") : iso ?? "";

    /// <summary>Declaração de opção/renúncia do vale-transporte (Decreto 10.854/2021), a partir da escolha da candidata.</summary>
    public static string? DeclaracaoVT(AdmissaoProcesso p, Empresa emp)
    {
        if (string.IsNullOrWhiteSpace(p.OpcaoValeTransporte)) return null;
        var quer = p.OpcaoValeTransporte.StartsWith("Sim");
        var det = quer ? p.OpcaoValeTransporte.Replace("Sim", "").Trim(' ', '—', '-') : "";
        var d = Dados(p);
        string V(string k) => d.TryGetValue(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
        var end = $"{V("logradouro")}, nº {V("numero")} {V("complemento")} – {V("bairro")}, {V("cidade")}/{V("uf")}, CEP {V("cep")}";
        var corpo = quer
            ? $@"<p>Eu, <b>{E(p.Nome.ToUpper(Br))}</b>, CPF {Cpf(p.Cpf)}, residente à {E(end)}, admitido(a) em {p.DataAdmissao:dd/MM/yyyy} no cargo de {E(p.Cargo)}, <b>OPTO pelo recebimento do Vale-Transporte</b>, nos termos da Lei nº 7.418/1985 e do Decreto nº 10.854/2021, para o deslocamento residência–trabalho–residência.</p>
<p>Meios de transporte / linhas informados: {E(string.IsNullOrWhiteSpace(det) ? "(a informar)" : det)}.</p>
<p>Autorizo o desconto de até 6% (seis por cento) do meu salário básico para custeio do benefício e comprometo-me a utilizá-lo exclusivamente no deslocamento residência–trabalho–residência, ciente de que a declaração falsa ou o uso indevido constitui falta grave (art. 482 da CLT). Comprometo-me a atualizar estas informações sempre que houver mudança de endereço ou de meio de transporte.</p>"
            : $@"<p>Eu, <b>{E(p.Nome.ToUpper(Br))}</b>, CPF {Cpf(p.Cpf)}, residente à {E(end)}, admitido(a) em {p.DataAdmissao:dd/MM/yyyy} no cargo de {E(p.Cargo)}, declaro que <b>NÃO desejo utilizar o benefício do Vale-Transporte</b>, previsto na Lei nº 7.418/1985 e no Decreto nº 10.854/2021, isentando a empregadora de seu fornecimento enquanto perdurar esta opção.</p>
<p>Estou ciente de que poderei solicitar o benefício a qualquer tempo, mediante nova declaração.</p>";
        var aceite = p.TermosAceitosEm is null ? "" : AdmissaoTextos.Carimbo(p);
        return $@"<h2>DECLARAÇÃO DE {(quer ? "OPÇÃO PELO" : "RENÚNCIA AO")} VALE-TRANSPORTE</h2>
<p>À <b>{E(Razao(emp))}</b><br>CNPJ {Cnpj(emp.Cnpj)}</p>{corpo}
<p style=""margin-top:24px"">{E(emp.Cidade)}/{E(emp.Uf)}, {(p.TermosAceitosEm ?? DateTime.UtcNow).AddHours(-3):dd/MM/yyyy}.</p>
<p style=""margin-top:40px"">______________________________________<br>{E(p.Nome.ToUpper(Br))} – CPF {Cpf(p.Cpf)}</p>{aceite}";
    }

    private static readonly (string k, string t)[] Campos =
    [
        ("dataNascimento", "Data de nascimento"), ("sexo", "Sexo"), ("estadoCivil", "Estado civil"), ("racaCor", "Raça/cor"),
        ("escolaridade", "Grau de instrução"), ("deficiencia", "Deficiência"), ("nacionalidade", "Nacionalidade"), ("naturalidade", "Naturalidade"),
        ("nomeMae", "Nome da mãe"), ("nomePai", "Nome do pai"), ("email", "E-mail"),
        ("rg", "RG"), ("rgOrgao", "Órgão emissor/UF"), ("rgEmissao", "Emissão do RG"), ("pis", "PIS/NIS"), ("primeiroEmprego", "Primeiro emprego"),
        ("ctpsTipo", "CTPS"), ("ctpsNumero", "CTPS nº"), ("ctpsSerie", "CTPS série"), ("ctpsUf", "CTPS UF"),
        ("temTitulo", "Tem título de eleitor"), ("titulo", "Título de eleitor"), ("tituloZona", "Zona"), ("tituloSecao", "Seção"), ("temReservista", "Tem reservista"), ("reservista", "Reservista"), ("temCnh", "Tem CNH"), ("cnh", "CNH"), ("temCertidao", "Tem certidão de nascimento/casamento"),
        ("cep", "CEP"), ("logradouro", "Logradouro"), ("numero", "Número"), ("complemento", "Complemento"), ("bairro", "Bairro"), ("cidade", "Cidade"), ("uf", "UF"),
        ("pix", "Chave Pix"), ("banco", "Banco"), ("agencia", "Agência"), ("conta", "Conta"),
        ("emergenciaNome", "Contato de emergência"), ("emergenciaFone", "Telefone de emergência"), ("uniforme", "Tamanho do uniforme"),
    ];

    /// <summary>Ficha cadastral com tudo o que o contador precisa para o registro/eSocial.</summary>
    public static string Ficha(AdmissaoProcesso p, Empresa emp, LocalEstoque? loja, List<AdmissaoDocumento> docs)
    {
        var d = Dados(p);
        string V(string k) => d.TryGetValue(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
        string Lin(string t, string? v) => string.IsNullOrWhiteSpace(v) ? "" : $"<tr><td style=\"width:38%;color:#555\">{E(t)}</td><td><b>{E(v)}</b></td></tr>";
        var sb = new StringBuilder();
        sb.Append($"<h2>FICHA DE ADMISSÃO – {E(p.Nome.ToUpper(Br))}</h2>");
        sb.Append($"<p>{E(Razao(emp))} – CNPJ {Cnpj(emp.Cnpj)}<br>Processo #{p.Codigo}</p>");
        sb.Append("<h3>Contratação</h3><table style=\"width:100%;border-collapse:collapse\">");
        sb.Append(Lin("Nome", p.Nome)).Append(Lin("CPF", Cpf(p.Cpf))).Append(Lin("Celular", p.Celular));
        sb.Append(Lin("Cargo/função", p.Cargo)).Append(Lin("Salário", p.Salario.ToString("C", Br))).Append(Lin("Data de admissão", p.DataAdmissao.ToString("dd/MM/yyyy")));
        sb.Append(Lin("Unidade (local de trabalho)", loja?.Nome)).Append(Lin("Contrato de experiência", string.IsNullOrWhiteSpace(p.PeriodoExperiencia) ? "Não (prazo indeterminado)" : p.PeriodoExperiencia + " dias"));
        sb.Append(Lin("Comissionado", p.Comissionado ? "Sim" : "Não")).Append(Lin("Banco de horas", p.BancoHoras ? "Sim (Anexo I)" : "Não"));
        sb.Append(Lin("Vale-transporte", p.OpcaoValeTransporte));
        sb.Append(Lin("Exame admissional", p.ExameData is null ? null : $"{p.ExameData:dd/MM/yyyy} – {p.ExameLocal} – {(p.ExameApto == true ? "APTO" : p.ExameApto == false ? "INAPTO" : "sem resultado")}"));
        sb.Append(Lin("Contrato aceito em", p.TermosAceitosEm?.AddHours(-3).ToString("dd/MM/yyyy HH:mm")));
        sb.Append("</table><h3>Dados pessoais e documentos</h3><table style=\"width:100%;border-collapse:collapse\">");
        foreach (var (k, t) in Campos)
            sb.Append(Lin(t, k is "dataNascimento" or "rgEmissao" ? Data(V(k)) : V(k)));
        sb.Append("</table>");
        if (d.TryGetValue("dependentes", out var deps) && deps.ValueKind == JsonValueKind.Array && deps.GetArrayLength() > 0)
        {
            sb.Append("<h3>Dependentes</h3><table style=\"width:100%;border-collapse:collapse\"><tr><th align=left>Nome</th><th align=left>Parentesco</th><th align=left>Nascimento</th><th align=left>CPF</th></tr>");
            foreach (var x in deps.EnumerateArray())
            {
                string F(string k) => x.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
                sb.Append($"<tr><td>{E(F("nome"))}</td><td>{E(F("parentesco"))}</td><td>{E(Data(F("nascimento")))}</td><td>{E(F("cpf"))}</td></tr>");
            }
            sb.Append("</table>");
        }
        sb.Append("<h3>Documentos anexados</h3><ul>");
        foreach (var x in docs) sb.Append($"<li>{E(x.Tipo)} – {E(x.NomeOriginal)}</li>");
        sb.Append(docs.Count == 0 ? "<li>(nenhum)</li>" : "").Append("</ul>");
        return sb.ToString();
    }
}

/// <summary>Área do contador: baixa o pacote de admissão (ficha + contrato aceito + declaração de VT + documentos).</summary>
[ApiController]
[Route("api/admissao-contador")]
[Authorize(Roles = "Administrador,Gerente,Contador")]
public class AdmissaoContadorController(SistemaDbContext db, IWebHostEnvironment env) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] Guid empresaId, CancellationToken ct)
    {
        var lojas = await db.LocaisEstoque.AsNoTracking().Select(x => new { x.Id, x.Nome }).ToDictionaryAsync(x => x.Id, x => x.Nome, ct);
        var l = await db.AdmissoesProcesso.AsNoTracking()
            .Where(x => x.EmpresaId == empresaId && x.DadosEnviadosEm != null && x.Etapa != AdmissaoProcesso.EtCancelado)
            .OrderByDescending(x => x.DataAdmissao)
            .Select(x => new { x.Id, x.Codigo, x.Nome, x.Cpf, x.Cargo, x.Salario, x.DataAdmissao, x.Etapa, x.TermosAceitosEm, x.LocalEstoqueId,
                Docs = db.AdmissoesDocumento.Count(d => d.ProcessoId == x.Id) })
            .ToListAsync(ct);
        return Ok(l.Select(x => new { x.Id, x.Codigo, x.Nome, x.Cpf, x.Cargo, x.Salario, x.DataAdmissao, x.Etapa, x.TermosAceitosEm, x.Docs,
            Loja = lojas.GetValueOrDefault(x.LocalEstoqueId) }));
    }

    [HttpGet("{id:guid}/pacote")]
    public async Task<IActionResult> Pacote(Guid id, CancellationToken ct)
    {
        var p = await db.AdmissoesProcesso.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null || p.DadosEnviadosEm is null) return NotFound();
        var emp = await db.Empresas.AsNoTracking().FirstAsync(x => x.Id == p.EmpresaId, ct);
        var loja = await db.LocaisEstoque.AsNoTracking().FirstOrDefaultAsync(x => x.Id == p.LocalEstoqueId, ct);
        var docs = await db.AdmissoesDocumento.AsNoTracking().Where(x => x.ProcessoId == id).OrderBy(x => x.CriadoEm).ToListAsync(ct);

        var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            void Txt(string nome, string html)
            {
                using var w = new StreamWriter(zip.CreateEntry(nome).Open(), new UTF8Encoding(true));
                w.Write(html);
            }
            Txt("01 - Ficha de admissao.html", AdmissaoDocumentos.Pagina("Ficha – " + p.Nome, AdmissaoFicha.Ficha(p, emp, loja, docs)));
            if (p.TermosTexto is not null)
                Txt("02 - Contrato e anexos aceitos.html", AdmissaoDocumentos.Pagina("Contrato aceito – " + p.Nome, p.TermosTexto + AdmissaoTextos.Carimbo(p)));
            var vt = AdmissaoFicha.DeclaracaoVT(p, emp);
            if (vt is not null) Txt("03 - Declaracao de vale-transporte.html", AdmissaoDocumentos.Pagina("Vale-transporte – " + p.Nome, vt));
            var pasta = AdmissaoTextos.Pasta(env);
            var usados = new HashSet<string>();
            foreach (var d in docs)
            {
                var c = Path.Combine(pasta, d.Arquivo);
                if (!System.IO.File.Exists(c)) continue;
                var baseNome = string.Concat(d.Tipo.Split(Path.GetInvalidFileNameChars())).Replace("/", "-");
                var nome = $"Documentos/{baseNome}{Path.GetExtension(d.Arquivo)}";
                for (var i = 2; !usados.Add(nome); i++) nome = $"Documentos/{baseNome} ({i}){Path.GetExtension(d.Arquivo)}";
                zip.CreateEntryFromFile(c, nome);
            }
        }
        ms.Position = 0;
        var arq = $"Admissao - {string.Concat(p.Nome.Split(Path.GetInvalidFileNameChars()))}.zip";
        return File(ms, "application/zip", arq);
    }
}
