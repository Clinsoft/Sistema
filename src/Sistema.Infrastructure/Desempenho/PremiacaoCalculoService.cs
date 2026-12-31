using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QRCoder;
using Sistema.Domain.Desempenho.Entities;
using Sistema.Domain.Vendas.Entities;
using Sistema.Infrastructure.Data;

namespace Sistema.Infrastructure.Desempenho;

public record MetaResolvida(decimal MetaLoja, decimal MetaIndividual, decimal BaseFaturamento, int Vendedores, bool Manual);
public record PremiacaoLinha(ResultadoPremio Res, string LojaNome, Guid LocalEstoqueId,
    decimal FaturamentoLoja, decimal MetaLoja, decimal PercentLoja, List<AvaliacaoDesempenhoSemanal> Avaliacoes);

/// <summary>Núcleo de cálculo do prêmio e geração do demonstrativo em PDF
/// (compartilhado entre o controller e o job de arquivamento).</summary>
public class PremiacaoCalculoService(SistemaDbContext db, MetaEfetivaService metaEfetiva)
{
    public async Task<Dictionary<Guid, MetaResolvida>> ResolverMetasAsync(
        Guid empresaId, int ano, int mes, ConfiguracaoPremiacao cfg, CancellationToken ct = default)
    {
        var baseIni = new DateTime(ano, mes, 1).AddMonths(-cfg.MesesBaseMeta);
        var baseFim = new DateTime(ano, mes, 1);

        var fatBase = (await db.Vendas.AsNoTracking()
            .Where(v => v.EmpresaId == empresaId && v.Status == StatusVenda.Finalizada
                && v.DataHora >= baseIni && v.DataHora < baseFim)
            .GroupBy(v => v.LocalEstoqueId)
            .Select(g => new { Loja = g.Key, Total = g.Sum(v => v.Total) }).ToListAsync(ct))
            .ToDictionary(x => x.Loja, x => x.Total);

        // Nº de colaboradores que divide a meta individual = equipe que trabalhou NAQUELE mês
        // (quem saiu depois conta; quem entrou depois não). Ver EquipeDoMes.
        var pessoas = await db.Usuarios.AsNoTracking()
            .Where(u => u.EmpresaId == empresaId && u.LocalEstoqueId != null
                && (u.Perfil == "Atendente" || u.Perfil == "Vendedor"))
            .Select(u => new { u.Id, Loja = u.LocalEstoqueId!.Value, u.Ativo, u.CriadoEm })
            .ToListAsync(ct);
        var vendasPessoa = (await db.Vendas.AsNoTracking()
            .Where(v => v.EmpresaId == empresaId && v.Status == StatusVenda.Finalizada && v.VendedorId != null)
            .GroupBy(v => v.VendedorId!.Value)
            .Select(g => new { Id = g.Key, Primeira = g.Min(v => v.DataHora), Ultima = g.Max(v => v.DataHora) })
            .ToListAsync(ct))
            .ToDictionary(x => x.Id);
        var equipeMes = pessoas.GroupBy(p => p.Loja).ToDictionary(g => g.Key, g => EquipeDoMes.Contar(ano, mes,
            g.Select(p =>
            {
                var venda = vendasPessoa.GetValueOrDefault(p.Id);
                // Sem nenhuma venda: o ativo conta desde o cadastro; o inativo não chegou a trabalhar.
                var inicioTrab = venda?.Primeira ?? (p.Ativo ? p.CriadoEm : (DateTime?)null);
                return (inicioTrab, p.Ativo ? (DateTime?)null : venda?.Ultima);
            })));

        var overrides = await db.MetasPremiacaoLoja.AsNoTracking()
            .Where(x => x.EmpresaId == empresaId && x.Ano == ano && x.Mes == mes)
            .ToDictionaryAsync(x => x.LocalEstoqueId, x => x, ct);

        // Meta do PLANEJAMENTO ANUAL (MetasVendaMensal) do mês/loja: fonte primária da meta de
        // premiação — as duas telas ficam sempre em sincronia. Só caímos no cálculo automático
        // (faturamento do mês anterior) quando a loja não tem planejamento definido no mês.
        var planejamento = (await db.MetasVendaMensal.AsNoTracking()
            .Where(x => x.EmpresaId == empresaId && x.Ano == ano && x.Mes == mes && x.LocalEstoqueId != null)
            .ToListAsync(ct))
            .GroupBy(x => x.LocalEstoqueId!.Value)
            .ToDictionary(g => g.Key, g => g.Last().Valor);

        // Reajuste dinâmico "sobe se bater": se meses anteriores fecharam acima da meta,
        // a meta do mês sobe proporcionalmente (plano intocado, calculado na hora).
        var fatoresReajuste = await metaEfetiva.FatoresAsync(empresaId, ano, mes, ct);

        var lojas = await db.LocaisEstoque.AsNoTracking()
            .Where(l => l.EmpresaId == empresaId).Select(l => l.Id).ToListAsync(ct);

        var dict = new Dictionary<Guid, MetaResolvida>();
        foreach (var loja in lojas)
        {
            var fat = fatBase.TryGetValue(loja, out var f) ? f : 0m;
            var media = Math.Round(fat / cfg.MesesBaseMeta, 2);
            var vend = equipeMes.TryGetValue(loja, out var vv) ? vv : 0;
            if (overrides.TryGetValue(loja, out var ov))
                // Override manual de premiação (se alguém gravar uma meta específica) ainda vence.
                dict[loja] = new MetaResolvida(ov.MetaLoja, ov.MetaIndividual, media, vend, true);
            else if (planejamento.TryGetValue(loja, out var metaPlan) && metaPlan > 0m)
            {
                // Puxa a meta do planejamento anual, aplica o reajuste "sobe se bater"
                // (nunca abaixo do plano); individual = meta ÷ equipe do mês.
                var fator = fatoresReajuste.GetValueOrDefault(loja, 1m);
                var metaEfet = MetaEfetivaService.Aplicar(metaPlan, fator);
                var metaInd = Math.Round(metaEfet / Math.Max(1, vend), 2);
                dict[loja] = new MetaResolvida(metaEfet, metaInd, media, vend, false);
            }
            else
            {
                // Meta automática = faturamento do mês anterior × Fator (100%); individual = meta ÷ equipe do mês.
                var metaLoja = Math.Round(media * cfg.FatorMetaLoja / 100m, 2);
                var metaInd = Math.Round(metaLoja / Math.Max(1, vend), 2);
                dict[loja] = new MetaResolvida(metaLoja, metaInd, media, vend, false);
            }
        }
        return dict;
    }

    public async Task<List<PremiacaoLinha>> CalcularAsync(Guid empresaId, int ano, int mes,
        Guid? apenasColaborador, CancellationToken ct = default)
    {
        var cfg = await db.ConfiguracoesPremiacao.AsNoTracking()
            .FirstOrDefaultAsync(c => c.EmpresaId == empresaId, ct) ?? ConfiguracaoPremiacao.Padrao(empresaId);
        var inicio = new DateTime(ano, mes, 1);
        var fimExcl = inicio.AddMonths(1);

        var metas = await ResolverMetasAsync(empresaId, ano, mes, cfg, ct);

        var lojas = await db.LocaisEstoque.AsNoTracking()
            .Where(l => l.EmpresaId == empresaId).ToDictionaryAsync(l => l.Id, l => l.Nome, ct);

        var fatLoja = (await db.Vendas.AsNoTracking()
            .Where(v => v.EmpresaId == empresaId && v.Status == StatusVenda.Finalizada
                && v.DataHora >= inicio && v.DataHora < fimExcl)
            .GroupBy(v => v.LocalEstoqueId)
            .Select(g => new { Loja = g.Key, Total = g.Sum(v => v.Total) }).ToListAsync(ct))
            .ToDictionary(x => x.Loja, x => x.Total);

        var vendaVendedor = (await db.Vendas.AsNoTracking()
            .Where(v => v.EmpresaId == empresaId && v.Status == StatusVenda.Finalizada
                && v.VendedorId != null && v.DataHora >= inicio && v.DataHora < fimExcl)
            .GroupBy(v => v.VendedorId!.Value)
            .Select(g => new { Vend = g.Key, Total = g.Sum(v => v.Total) }).ToListAsync(ct))
            .ToDictionary(x => x.Vend, x => x.Total);

        var avaliacoes = (await db.AvaliacoesDesempenho.AsNoTracking()
            .Where(a => a.EmpresaId == empresaId && a.Ano == ano && a.Mes == mes).ToListAsync(ct))
            .GroupBy(a => a.ColaboradorId).ToDictionary(g => g.Key, g => g.ToList());

        var apuracoes = await db.ApuracoesPremiacao.AsNoTracking()
            .Where(a => a.EmpresaId == empresaId && a.Ano == ano && a.Mes == mes)
            .ToDictionaryAsync(a => a.ColaboradorId, a => a, ct);

        // Faltas da escala (RH → Escala de Trabalho). Dia futuro ainda não conta; atestado não é falta.
        var hojeFalta = DateTime.Today;
        var faltas = (await db.EscalasDia.AsNoTracking()
            .Where(e => e.EmpresaId == empresaId && e.Tipo == "Falta"
                && e.Data >= inicio && e.Data < fimExcl && e.Data <= hojeFalta)
            .Select(e => new { e.UsuarioId, e.Data }).ToListAsync(ct))
            .GroupBy(e => e.UsuarioId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<DateTime>)g.Select(x => x.Data).Distinct().Order().ToList());

        // Penalidades por conversa do WhatsApp não respondida em 6h úteis (descontam performance).
        var penalidadesWhats = (await db.PenalidadesAtendimentoWhatsApp.AsNoTracking()
            .Where(p => p.EmpresaId == empresaId && p.Ano == ano && p.Mes == mes)
            .GroupBy(p => p.ColaboradorId)
            .Select(g => new { ColaboradorId = g.Key, Pontos = g.Sum(x => x.Pontos) })
            .ToListAsync(ct))
            .ToDictionary(x => x.ColaboradorId, x => x.Pontos);

        var hoje = DateTime.Today;
        var lojasComVencido = new HashSet<Guid>(await db.Lotes.AsNoTracking()
            .Where(l => l.EmpresaId == empresaId && l.Quantidade > 0
                && l.DataValidade != null && l.DataValidade < hoje)
            .Select(l => l.LocalEstoqueId).Distinct().ToListAsync(ct));

        // Lojas com validade/lote NÃO lançado há mais de 7 dias da EMISSÃO da NF-e (inclui prazo
        // de entrega da transportadora). Penaliza -10 no desempenho da loja. Notas jul/2026 e
        // anteriores, ou dispensadas (ValidadePendenteIgnorada), não contam.
        var inicioControleValidade = new DateTime(2026, 8, 1);
        var limiteAtrasoValidade = hoje.AddDays(-7);
        var lojasValidadeAtrasada = new HashSet<Guid>(await db.EntradasNFe.AsNoTracking()
            .Where(e => e.EmpresaId == empresaId
                && e.Status == Sistema.Domain.Fiscal.Entities.StatusEntradaNFe.Processada
                && !e.ValidadePendenteIgnorada
                && e.DataEmissao >= inicioControleValidade
                && e.DataEmissao <= limiteAtrasoValidade
                && e.Itens.Any(i => i.LoteId == null && i.ProdutoId != null
                    && db.Produtos.Any(p => p.Id == i.ProdutoId && p.ControlarValidade)))
            .Select(e => e.LocalEstoqueId).Distinct().ToListAsync(ct));

        var idsAtividade = new HashSet<Guid>(vendaVendedor.Keys);
        idsAtividade.UnionWith(avaliacoes.Keys);
        idsAtividade.UnionWith(apuracoes.Keys);
        if (apenasColaborador.HasValue)
            idsAtividade = new HashSet<Guid> { apenasColaborador.Value };

        var roster = await db.Usuarios.AsNoTracking()
            .Where(u => u.EmpresaId == empresaId && u.LocalEstoqueId != null && idsAtividade.Contains(u.Id))
            .Select(u => new { u.Id, u.Nome, u.LocalEstoqueId })
            .ToListAsync(ct);

        var lista = new List<PremiacaoLinha>();
        foreach (var u in roster)
        {
            var loja = u.LocalEstoqueId!.Value;
            var metaTup = metas.TryGetValue(loja, out var mt) ? mt : new MetaResolvida(0, 0, 0, 0, false);
            var metaLoja = metaTup.MetaLoja;
            var metaInd = metaTup.MetaIndividual;
            var valorBaseLoja = cfg.ValorBaseDinamico && metaInd > 0
                ? Math.Round(metaInd * cfg.PercentFaturamentoPremio / 100m, 2)
                : cfg.ValorBase;
            var fat = fatLoja.TryGetValue(loja, out var f) ? f : 0;
            var vendaInd = vendaVendedor.TryGetValue(u.Id, out var vi) ? vi : 0;
            var avalsU = avaliacoes.TryGetValue(u.Id, out var av) ? av : new List<AvaliacaoDesempenhoSemanal>();
            var temVencido = lojasComVencido.Contains(loja);
            decimal perf = 0, descValidade = 0;
            if (avalsU.Count > 0)
            {
                if (temVencido)
                {
                    perf = Math.Round(avalsU.Average(a => Math.Max(0, a.Pontos - 10m * (int)a.Validade / 100m)), 1);
                    descValidade = Math.Round(avalsU.Average(a => 10m * (int)a.Validade / 100m), 1);
                }
                else perf = Math.Round(avalsU.Average(a => a.Pontos), 1);
            }
            var apu = apuracoes.TryGetValue(u.Id, out var ap) ? ap : null;

            // Desconto por conversas do WhatsApp não respondidas em 6h úteis.
            // (desconta a soma dos pontos — cada ocorrência tira 10, sem teto.)
            var descWhats = penalidadesWhats.TryGetValue(u.Id, out var dw) ? dw : 0m;
            if (descWhats > 0) perf = Math.Max(0, perf - descWhats);

            // Desconto por validade/lote não lançado em 7 dias (por loja da nota).
            decimal descValidadeLanc = 0;
            if (lojasValidadeAtrasada.Contains(loja) && perf > 0)
            {
                descValidadeLanc = Math.Min(perf, 10m);
                perf = Math.Max(0, perf - 10m);
            }

            var res = CalculoPremiacao.Calcular(u.Id, u.Nome, loja, fat, metaLoja, vendaInd, metaInd,
                perf, avalsU.Count, cfg, valorBaseLoja, apu, ano, descValidade, descWhats, descValidadeLanc,
                faltas.GetValueOrDefault(u.Id));
            var pctLoja = metaLoja > 0 ? Math.Round(fat / metaLoja * 100, 1) : 0;
            lista.Add(new PremiacaoLinha(res, lojas.TryGetValue(loja, out var ln) ? ln : "—", loja, fat, metaLoja, pctLoja, avalsU));
        }
        return lista;
    }

    public byte[] GerarDemonstrativoPdf(PremiacaoLinha t, string empresaNome, int ano, int mes, string urlVerif)
    {
        var r = t.Res;
        string M(decimal v) => "R$ " + v.ToString("N2", new System.Globalization.CultureInfo("pt-BR"));
        var qr = GerarQrPng(urlVerif);

        var pdf = Document.Create(doc => doc.Page(page =>
        {
            page.Margin(36); page.Size(PageSizes.A4);
            page.DefaultTextStyle(x => x.FontSize(10).FontColor("#1b241e"));
            page.Header().Column(h =>
            {
                h.Item().Text("Demonstrativo de Premiação por Desempenho").FontSize(15).Bold().FontColor("#b5852a");
                h.Item().Text($"Competência {mes:00}/{ano} · {empresaNome}").FontSize(10).FontColor("#666");
            });
            page.Content().PaddingVertical(14).Column(c =>
            {
                c.Spacing(6);
                void Linha(string k, string v, bool destaque = false) => c.Item().Row(row =>
                {
                    row.ConstantItem(210).Text(k).FontColor("#555").SemiBold();
                    var span = row.RelativeItem().Text(v);
                    span.FontSize(destaque ? 13 : 10).FontColor(destaque ? "#1e7a46" : "#1b241e");
                    if (destaque) span.Bold();
                });

                Linha("Colaborador(a):", r.Colaborador);
                Linha("Loja:", t.LojaNome);
                c.Item().PaddingVertical(4).LineHorizontal(0.5f).LineColor("#e0e0e0");
                // O PDF vai para a colaboradora: mostra a meta a vender, nunca o faturamento da loja.
                var metaLoja = CalculoPremiacao.MetaParaPremio(r.MetaLoja, ano);
                var metaInd = CalculoPremiacao.MetaParaPremio(r.MetaIndividual, ano);
                Linha("Meta da loja:", $"{M(metaLoja)}  ({(r.FaturamentoLoja >= metaLoja && metaLoja > 0 ? "atingida" : "não atingida")})");
                Linha("Minha meta:", M(metaInd));
                Linha("Minhas vendas:", M(r.VendaIndividual));
                Linha("Performance comercial:", $"{r.PerformancePercent:0.#}% ({r.SemanasAvaliadas} semana(s))"
                    + (r.DescontoValidade > 0 ? $"  — desconto validade: -{r.DescontoValidade:0.#}" : ""));
                c.Item().PaddingVertical(4).LineHorizontal(0.5f).LineColor("#e0e0e0");
                Linha("Valor base:", M(r.BaseLoja));
                if (!CalculoPremiacao.ExigeMinimoMeta(ano)) Linha("Fator individual:", $"{r.FatorIndividual * 100:0}%");
                Linha("Prêmio do mês:", M(r.Premio), destaque: true);
                if (r.Premio == 0 && !string.IsNullOrEmpty(r.Motivo))
                    c.Item().PaddingTop(4).Background("#F6EDD9").Padding(8).Text($"Sem prêmio neste mês: {r.Motivo}").FontSize(9).FontColor("#9a6b18");
                c.Item().PaddingTop(8).Text($"Cálculo: Valor base × {(CalculoPremiacao.ExigeMinimoMeta(ano) ? "" : "Fator individual × ")}Performance% (conforme o Regulamento). Documento informativo; o prêmio, quando devido, segue as condições do regulamento.")
                    .FontSize(8).FontColor("#777");
            });
            page.Footer().PaddingTop(8).Row(f =>
            {
                f.ConstantItem(58).Image(qr).FitArea();
                f.RelativeItem().PaddingLeft(8).AlignMiddle().Column(col =>
                {
                    col.Item().Text("Verificação (aponte a câmera)").FontSize(8).SemiBold().FontColor("#555");
                    col.Item().Text($"Gerado em {DateTime.Now:dd/MM/yyyy HH:mm}").FontSize(7).FontColor("#999");
                });
            });
        }));
        return pdf.GeneratePdf();
    }

    public static byte[] GerarQrPng(string texto)
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(texto, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(8);
    }
}
