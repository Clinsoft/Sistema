using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sistema.Domain.Financeiro.Entities;
using Sistema.Infrastructure.Data;
using Sistema.Infrastructure.Equipe;
using Sistema.Infrastructure.Jobs;

namespace Sistema.API.Controllers.Equipe;

/// <summary>
/// Previsão de rescisão (CLT) para planejamento — não substitui o cálculo do contador.
/// Cobre: saldo de salário, aviso prévio (trabalhado/indenizado/não cumprido/dispensado, proporcional Lei 12.506),
/// 13º e férias proporcionais (avos ≥15 dias, com projeção do aviso indenizado), férias vencidas + 1/3,
/// contrato de experiência (arts. 479/480), FGTS 8% rescisório e multa 40%/20% (estimada), INSS empregado.
/// </summary>
[ApiController]
[Route("api/rescisao")]
[Authorize(Roles = "Administrador,Gerente")]
public class RescisaoController(SistemaDbContext db) : ControllerBase
{
    public record PreverReq(Guid UsuarioId, string Tipo, DateTime DataSaida, string Aviso, int FeriasVencidas,
        DateTime? FimExperiencia);
    public record Linha(string Descricao, string Referencia, decimal Valor, string Natureza);   // Natureza: provento | desconto | info

    private static decimal R(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    /// <summary>Meses (avos) entre ini e fim: cada mês civil conta se tiver ≥15 dias no intervalo.</summary>
    private static int AvosCivis(DateTime ini, DateTime fim)
    {
        var n = 0;
        for (var m = new DateTime(ini.Year, ini.Month, 1); m <= fim; m = m.AddMonths(1))
        {
            var a = ini > m ? ini : m;
            var ultimo = m.AddMonths(1).AddDays(-1);
            var b = fim < ultimo ? fim : ultimo;
            if ((b - a).Days + 1 >= 15) n++;
        }
        return n;
    }

    /// <summary>Avos de férias no período aquisitivo: meses completos desde o início + fração ≥15 dias.</summary>
    private static int AvosAquisitivo(DateTime inicio, DateTime fim)
    {
        var n = 0; var p = inicio;
        while (p.AddMonths(1).AddDays(-1) <= fim && n < 12) { n++; p = p.AddMonths(1); }
        if (n < 12 && (fim - p).Days + 1 >= 15) n++;
        return n;
    }

    [HttpPost("prever")]
    public async Task<IActionResult> Prever([FromBody] PreverReq r, CancellationToken ct)
    {
        var res = await Calcular(r, ct);
        return res.erro is not null ? BadRequest(new { mensagem = res.erro }) : Ok(res.dados);
    }

    private async Task<(object? dados, string? erro, string? nome, Guid? loja, decimal liquido, decimal fgtsTotal, DateTime venc)> Calcular(PreverReq r, CancellationToken ct)
    {
        var u = await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(x => x.Id == r.UsuarioId, ct);
        if (u is null) return (null, "Colaboradora não encontrada.", null, null, 0, 0, default);
        if (u.Salario is not > 0) return (null, "Cadastre o salário da colaboradora antes de prever a rescisão.", null, null, 0, 0, default);
        if (u.DataAdmissao is null) return (null, "Cadastre a data de admissão da colaboradora antes de prever a rescisão.", null, null, 0, 0, default);

        var S = u.Salario.Value;
        var adm = u.DataAdmissao.Value.Date;
        var saida = r.DataSaida.Date;
        if (saida < adm) return (null, "A data de saída é anterior à admissão.", null, null, 0, 0, default);
        var tipo = r.Tipo;   // PedidoDemissao | SemJustaCausa | FimExperiencia | Acordo
        var aviso = r.Aviso; // Trabalhado | Indenizado | NaoCumprido | Dispensado
        var anos = 0; while (adm.AddYears(anos + 1) <= saida) anos++;
        var fimExp = r.FimExperiencia?.Date ?? adm.AddDays(89);   // padrão 45+45
        var emExperiencia = saida < fimExp;
        var linhas = new List<Linha>();
        var avisos = new List<string>();

        // Saldo de salário (dias trabalhados no mês da saída)
        var iniMes = new DateTime(saida.Year, saida.Month, 1);
        var diasSaldo = (saida - (adm > iniMes ? adm : iniMes)).Days + 1;
        var saldo = R(S / 30m * Math.Min(diasSaldo, 30));
        linhas.Add(new("Saldo de salário", $"{diasSaldo} dia(s)", saldo, "provento"));

        // Aviso prévio
        decimal avisoInden = 0; var diasAviso = 0; var projecao = saida;
        decimal descontoAviso = 0;
        if (tipo == "SemJustaCausa" && !emExperiencia)
        {
            diasAviso = Math.Min(30 + 3 * anos, 90);
            if (aviso == "Indenizado")
            {
                avisoInden = R(S / 30m * diasAviso);
                linhas.Add(new("Aviso prévio indenizado", $"{diasAviso} dias", avisoInden, "provento"));
                projecao = saida.AddDays(diasAviso);
            }
            else avisos.Add($"Aviso trabalhado: {diasAviso} dias (com redução de 2h/dia ou 7 dias corridos).");
        }
        else if (tipo == "Acordo" && !emExperiencia)
        {
            diasAviso = Math.Min(30 + 3 * anos, 90);
            if (aviso == "Indenizado")
            {
                avisoInden = R(S / 30m * diasAviso / 2m);
                linhas.Add(new("Aviso prévio indenizado (metade — acordo)", $"{diasAviso}/2 dias", avisoInden, "provento"));
                projecao = saida.AddDays(diasAviso);
            }
        }
        else if (tipo == "PedidoDemissao" && !emExperiencia)
        {
            if (aviso == "NaoCumprido")
            {
                descontoAviso = R(S);
                linhas.Add(new("Desconto do aviso prévio não cumprido", "30 dias", descontoAviso, "desconto"));
            }
            else if (aviso == "Dispensado") avisos.Add("Aviso dispensado pela empresa: sem desconto e sem pagamento do aviso.");
            else avisos.Add("Aviso trabalhado: 30 dias trabalhados normalmente (entram como salário).");
        }

        // Contrato de experiência rompido antes do fim (arts. 479 e 480)
        if (emExperiencia && tipo is "SemJustaCausa" or "PedidoDemissao")
        {
            var diasRest = (fimExp - saida).Days;
            var metade = R(S / 30m * diasRest / 2m);
            if (tipo == "SemJustaCausa")
                linhas.Add(new("Indenização art. 479 (metade dos dias restantes da experiência)", $"{diasRest} dias restantes", metade, "provento"));
            else
                avisos.Add($"Experiência rompida pela colaboradora: pelo art. 480 ela pode ter que indenizar a empresa em até R$ {metade:N2} " +
                    $"(metade dos {diasRest} dias restantes), limitado ao prejuízo comprovado. Não foi descontado — decida com o contador.");
        }
        if (tipo == "FimExperiencia" && saida < fimExp.AddDays(-1))
            avisos.Add($"O contrato de experiência termina em {fimExp:dd/MM/yyyy}; a saída informada é antes disso.");

        // 13º proporcional (ano civil da projeção)
        var ini13 = new DateTime(projecao.Year, 1, 1); if (adm > ini13) ini13 = adm;
        var avos13 = AvosCivis(ini13, projecao);
        var dec13 = R(S / 12m * avos13);
        linhas.Add(new("13º salário proporcional", $"{avos13}/12", dec13, "provento"));

        // Férias vencidas + 1/3
        decimal ferVenc = 0;
        if (r.FeriasVencidas > 0)
        {
            ferVenc = R(S * r.FeriasVencidas);
            linhas.Add(new("Férias vencidas", $"{r.FeriasVencidas} período(s)", ferVenc, "provento"));
            linhas.Add(new("1/3 sobre férias vencidas", "", R(ferVenc / 3m), "provento"));
        }

        // Férias proporcionais + 1/3 (período aquisitivo atual)
        var iniAq = adm.AddYears(anos);
        var avosFer = AvosAquisitivo(iniAq, projecao);
        var ferProp = R(S / 12m * avosFer);
        linhas.Add(new("Férias proporcionais", $"{avosFer}/12", ferProp, "provento"));
        linhas.Add(new("1/3 sobre férias proporcionais", "", R(ferProp / 3m), "provento"));

        // Descontos: INSS sobre saldo e sobre 13º (separados). Férias e aviso indenizados não têm INSS.
        var inssSaldo = FolhaPagamentoJob.InssEmpregado(saldo);
        var inss13 = FolhaPagamentoJob.InssEmpregado(dec13);
        if (inssSaldo > 0) linhas.Add(new("INSS sobre saldo de salário", "tabela 2026", inssSaldo, "desconto"));
        if (inss13 > 0) linhas.Add(new("INSS sobre 13º", "tabela 2026", inss13, "desconto"));

        var proventos = linhas.Where(l => l.Natureza == "provento").Sum(l => l.Valor);
        var descontos = linhas.Where(l => l.Natureza == "desconto").Sum(l => l.Valor);
        var liquido = Math.Max(0, proventos - descontos);
        if (proventos - descontos < 0) avisos.Add("Os descontos passam dos proventos: o líquido ficou zerado (o restante não pode ser cobrado na rescisão além do limite legal).");

        // Encargos da empresa: FGTS 8% rescisório (saldo + 13º + aviso indenizado) e multa estimada
        var fgtsMes = R((saldo + dec13 + avisoInden) * 0.08m);
        var mesesCasa = (saida.Year - adm.Year) * 12 + saida.Month - adm.Month + 1;
        var saldoFgtsEstimado = R(S * 0.08m * Math.Max(mesesCasa - 1, 0) + fgtsMes);
        decimal multa = 0;
        if (tipo == "SemJustaCausa") multa = R(saldoFgtsEstimado * 0.40m);
        else if (tipo == "Acordo") multa = R(saldoFgtsEstimado * 0.20m);
        // Se o desligamento já está registrado, usa as datas dele; senão, conta da saída informada.
        var ck = await db.ChecklistsDesligamento.AsNoTracking().FirstOrDefaultAsync(c => c.UsuarioId == u.Id, ct);
        var iniPrazo = ck is not null && ck.DataSaida.Date == saida ? DesligamentoService.InicioPrazo(ck) : saida;
        var venc = DesligamentoService.Prazo(iniPrazo, await DesligamentoService.Feriados(db, u.EmpresaId, u.LocalEstoqueId, ct));
        var custo = liquido + inssSaldo + inss13 + fgtsMes + multa;   // o INSS retido também sai do caixa (recolhido via guia)

        var direitos = tipo switch
        {
            "PedidoDemissao" => "Sem multa de 40%, sem saque do FGTS e sem seguro-desemprego.",
            "SemJustaCausa" => "Multa de 40% do FGTS, saque do FGTS e seguro-desemprego (se cumprir os requisitos).",
            "Acordo" => "Multa de 20% do FGTS, saque de até 80% do FGTS, sem seguro-desemprego (art. 484-A).",
            _ => "Fim normal da experiência: sem aviso, sem multa; pode sacar o FGTS.",
        };

        return (new
        {
            nome = u.Nome, salario = S, admissao = adm.ToString("yyyy-MM-dd"), anosCasa = anos, emExperiencia,
            fimExperiencia = fimExp.ToString("yyyy-MM-dd"), projecao = projecao.ToString("yyyy-MM-dd"),
            linhas, proventos, descontos, liquido,
            empresa = new { fgtsRescisorio = fgtsMes, multaFgts = multa, saldoFgtsEstimado, inssRecolher = inssSaldo + inss13, custoTotal = R(custo) },
            vencimento = venc.ToString("yyyy-MM-dd"), direitos, avisos,
        }, null, u.Nome, u.LocalEstoqueId, liquido, fgtsMes + multa, venc);
    }

    private const string JaLancadaMsg = "A rescisão desta pessoa já está em Contas a Pagar. Edite ou cancele a conta existente para lançar de novo.";

    /// <summary>Conta de rescisão não cancelada da pessoa (inclusive a digitada à mão, sem beneficiário).</summary>
    private Task<LancamentoFinanceiro?> JaLancada(Guid empresaId, Guid usuarioId, string nome, CancellationToken ct)
        => db.LancamentosFinanceiros.AsNoTracking().FirstOrDefaultAsync(l => l.EmpresaId == empresaId && l.Tipo == TipoLancamento.ContaPagar
            && l.Status != StatusLancamento.Cancelado
            && (((l.Descricao.StartsWith("Rescisão")) && (l.ColaboradorId == usuarioId || l.Descricao.Contains(nome)))
                || (l.Descricao.StartsWith("FGTS rescisório") && l.ColaboradorId == usuarioId)), ct);

    public record ContadorReq(Guid UsuarioId, decimal Liquido, DateTime Vencimento, decimal? Fgts, DateTime? VencimentoFgts);

    /// <summary>Nome, loja e prazo legal (pelo desligamento) para abrir o lançamento já preenchido.</summary>
    [HttpGet("contador/{usuarioId:guid}")]
    public async Task<IActionResult> DadosContador(Guid usuarioId, CancellationToken ct)
    {
        var u = await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(x => x.Id == usuarioId, ct);
        if (u is null) return NotFound(new { mensagem = "Colaboradora não encontrada." });
        var ck = await db.ChecklistsDesligamento.AsNoTracking().FirstOrDefaultAsync(c => c.EmpresaId == u.EmpresaId && c.UsuarioId == u.Id, ct);
        var loja = await db.LocaisEstoque.AsNoTracking().Where(l => l.Id == u.LocalEstoqueId).Select(l => l.Nome).FirstOrDefaultAsync(ct);
        var prazo = ck is null ? (DateTime?)null : DesligamentoService.Prazo(DesligamentoService.InicioPrazo(ck),
            await DesligamentoService.Feriados(db, u.EmpresaId, u.LocalEstoqueId, ct));
        var conta = await JaLancada(u.EmpresaId, u.Id, u.Nome, ct);
        return Ok(new { nome = u.Nome, loja, prazo = prazo?.ToString("yyyy-MM-dd"),
            existente = conta is null ? null : new { conta.Descricao, conta.ValorOriginal, vencimento = conta.DataVencimento.ToString("yyyy-MM-dd") } });
    }

    /// <summary>Lança em Contas a Pagar os valores oficiais informados pelo contador (sem cálculo do sistema).</summary>
    [HttpPost("lancar-contador")]
    public async Task<IActionResult> LancarContador([FromBody] ContadorReq r, CancellationToken ct)
    {
        var u = await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(x => x.Id == r.UsuarioId, ct);
        if (u is null) return NotFound(new { mensagem = "Colaboradora não encontrada." });
        if (r.Liquido <= 0) return BadRequest(new { mensagem = "Informe o valor líquido da rescisão." });
        if (r.Vencimento.Year < 2020) return BadRequest(new { mensagem = "Informe o vencimento." });
        if (r.Fgts < 0) return BadRequest(new { mensagem = "Valor do FGTS inválido." });
        if (await JaLancada(u.EmpresaId, u.Id, u.Nome, ct) is not null) return BadRequest(new { mensagem = JaLancadaMsg });

        var doc = $"RESCISAO {u.Id:N}"[..20];
        void Lancar(string desc, decimal valor, DateTime venc, string categoria, string beneficiario)
        {
            var l = LancamentoFinanceiro.Criar(u.EmpresaId, TipoLancamento.ContaPagar, desc, R(valor), venc.Date,
                documentoOrigem: doc, colaboradorId: u.Id, localEstoqueId: u.LocalEstoqueId);
            l.DefinirClassificacao(categoria, beneficiario, "Valor informado pelo contador.");
            db.LancamentosFinanceiros.Add(l);
        }
        Lancar($"Rescisão — {u.Nome}", r.Liquido, r.Vencimento, "Pessoas", u.Nome);
        if (r.Fgts > 0) Lancar($"FGTS rescisório — {u.Nome}", r.Fgts.Value, r.VencimentoFgts ?? r.Vencimento, "Impostos", "FGTS Digital");
        await db.SaveChangesAsync(ct);
        return Ok(new { contas = r.Fgts > 0 ? 2 : 1 });
    }

    /// <summary>Lança a rescisão prevista em Contas a Pagar (líquido + FGTS/multa), na loja da colaboradora.</summary>
    [HttpPost("lancar")]
    public async Task<IActionResult> Lancar([FromBody] PreverReq r, CancellationToken ct)
    {
        var c = await Calcular(r, ct);
        if (c.erro is not null) return BadRequest(new { mensagem = c.erro });
        var u = await db.Usuarios.AsNoTracking().FirstAsync(x => x.Id == r.UsuarioId, ct);
        var doc = $"RESCISAO {r.UsuarioId:N}"[..20];
        var descLiq = $"Rescisão (previsão) — {c.nome}";
        var descFgts = $"FGTS rescisório (previsão) — {c.nome}";
        if (await JaLancada(u.EmpresaId, u.Id, u.Nome, ct) is not null)
            return BadRequest(new { mensagem = JaLancadaMsg });

        var l1 = LancamentoFinanceiro.Criar(u.EmpresaId, TipoLancamento.ContaPagar, descLiq, c.liquido, c.venc,
            documentoOrigem: doc, colaboradorId: u.Id, localEstoqueId: c.loja);
        l1.DefinirClassificacao("Pessoas", c.nome, $"Previsão de rescisão ({r.Tipo}), saída {r.DataSaida:dd/MM/yyyy}. Conferir com o contador.");
        db.LancamentosFinanceiros.Add(l1);
        var n = 1;
        if (c.fgtsTotal > 0)
        {
            var l2 = LancamentoFinanceiro.Criar(u.EmpresaId, TipoLancamento.ContaPagar, descFgts, c.fgtsTotal, c.venc,
                documentoOrigem: doc, colaboradorId: u.Id, localEstoqueId: c.loja);
            l2.DefinirClassificacao("Impostos", "FGTS Digital", "FGTS 8% rescisório + multa (estimada). Conferir com o contador.");
            db.LancamentosFinanceiros.Add(l2);
            n++;
        }
        await db.SaveChangesAsync(ct);
        return Ok(new { contas = n });
    }
}
