using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sistema.API.Extensions;
using Sistema.Domain.Compras.Entities;
using Sistema.Domain.Financeiro.Entities;
using Sistema.Domain.Fiscal.Entities;
using Sistema.Domain.Vendas.Entities;
using Sistema.Infrastructure.Data;

namespace Sistema.API.Controllers;

/// <summary>Alertas do sininho (barra superior): etiquetas, estoque, validade, contas.</summary>
[ApiController]
[Route("api/notificacoes")]
[Authorize]
public class NotificacoesController(SistemaDbContext db) : ControllerBase
{
    // Validade pendente só a partir daqui (jul/2026 e anterior = backlog ignorado).
    private static readonly DateTime InicioControleValidade = new(2026, 8, 1);

    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] Guid empresaId, CancellationToken ct)
    {
        var hoje = DateTime.Today;
        var limiteValidade = hoje.AddDays(15);

        // Perfil/loja do usuário logado (do JWT):
        //  • Financeiro (contas vencidas) → só Administrador/Financeiro.
        //  • Etiqueta/estoque (tarefas de gestão, sem separação por loja) → não para atendente.
        //  • Validade → filtrada pela loja do atendente (o lote tem loja).
        var ehAtendente = User.EhAtendente();
        var ehGestao = User.IsInRole("Administrador") || User.IsInRole("Financeiro");
        // Loja do usuário (claim). QUALQUER usuário vinculado a uma loja (atendente, gerente…)
        // vê os alertas por loja SÓ da sua unidade; sem vínculo (ex.: admin) vê de todas.
        var lojaUsuario = User.LojaClaim();

        // Etiquetas desatualizadas: por LOJA quando o usuário tem unidade (conta só as que
        // ESTA loja vende e ainda não reimprimiu desde a mudança de preço); admin vê o total.
        // Atendente vinculada a uma loja TAMBÉM vê (só as da unidade dela, pra reimprimir).
        int etiquetas;
        if (lojaUsuario is Guid lojaEtq)
        {
            var desde90 = hoje.AddDays(-90);
            var desat = await db.Produtos
                .Where(p => p.EmpresaId == empresaId && p.Ativo && p.EtiquetaDesatualizada)
                .Select(p => new { p.Id, p.PrecoAtualizadoEm }).ToListAsync(ct);
            var ids = desat.Select(x => x.Id).ToList();
            var vendidos = (await (from iv in db.Set<ItemVenda>()
                                   join v in db.Set<Venda>() on iv.VendaId equals v.Id
                                   where v.LocalEstoqueId == lojaEtq && ids.Contains(iv.ProdutoId) && v.DataHora >= desde90
                                   select iv.ProdutoId).Distinct().ToListAsync(ct)).ToHashSet();
            // Também conta se a loja TEM saldo do produto (mesmo sem venda em 90d).
            var comSaldoEtq = (await db.MovimentacoesEstoque.AsNoTracking()
                .Where(m => m.EmpresaId == empresaId && m.LocalEstoqueId == lojaEtq && ids.Contains(m.ProdutoId))
                .GroupBy(m => m.ProdutoId)
                .Select(g => new { ProdutoId = g.Key, Saldo = g.Sum(m =>
                    m.Tipo == Sistema.Domain.Estoque.Entities.TipoMovimentacao.Entrada
                    || m.Tipo == Sistema.Domain.Estoque.Entities.TipoMovimentacao.AjustePositivo
                    || m.Tipo == Sistema.Domain.Estoque.Entities.TipoMovimentacao.Devolucao ? m.Quantidade
                  : m.Tipo == Sistema.Domain.Estoque.Entities.TipoMovimentacao.Saida
                    || m.Tipo == Sistema.Domain.Estoque.Entities.TipoMovimentacao.AjusteNegativo ? -m.Quantidade
                  : m.Tipo == Sistema.Domain.Estoque.Entities.TipoMovimentacao.Transferencia
                    && m.DocumentoOrigem != null && m.DocumentoOrigem.StartsWith("TRANSF<-") ? m.Quantidade
                  : m.Tipo == Sistema.Domain.Estoque.Entities.TipoMovimentacao.Transferencia ? -m.Quantidade : 0m) })
                .ToListAsync(ct)).Where(x => x.Saldo > 0).Select(x => x.ProdutoId).ToHashSet();
            var imp = (await db.EtiquetasImpressasLoja
                    .Where(e => e.LocalEstoqueId == lojaEtq && ids.Contains(e.ProdutoId)).ToListAsync(ct))
                .ToDictionary(e => e.ProdutoId, e => e.ImpressaEm);
            etiquetas = desat.Count(x => (vendidos.Contains(x.Id) || comSaldoEtq.Contains(x.Id))
                && !(imp.TryGetValue(x.Id, out var im) && (x.PrecoAtualizadoEm == null || im >= x.PrecoAtualizadoEm)));
        }
        else etiquetas = await db.Produtos.CountAsync(p =>
            p.EmpresaId == empresaId && p.Ativo && p.EtiquetaDesatualizada, ct);

        var estoqueBaixo = ehAtendente ? 0 : await db.Produtos.CountAsync(p =>
            p.EmpresaId == empresaId && p.Ativo && p.EstoqueMinimo > 0
            && p.EstoqueAtual <= p.EstoqueMinimo, ct);

        // Produtos NUNCA vendidos que estão à venda (encalhados na prateleira): ativo, com
        // estoque e PREÇO cadastrado (= tem etiqueta de preço) e SEM nenhuma venda registrada
        // na empresa. Alerta global (produto/estoque é global). Mostrado TAMBÉM para a atendente
        // (ela está no balcão e pode conferir/etiquetar/empurrar esses produtos).
        var jaVendidos = db.Set<ItemVenda>()
            .Join(db.Set<Venda>(), iv => iv.VendaId, v => v.Id, (iv, v) => new { iv.ProdutoId, v.EmpresaId })
            .Where(x => x.EmpresaId == empresaId)
            .Select(x => x.ProdutoId);
        var baseEncalhado = db.Produtos.Where(p => p.EmpresaId == empresaId && p.Ativo
            && p.EstoqueAtual > 0 && p.PrecoVenda > 0 && !jaVendidos.Contains(p.Id));
        // SEM etiqueta (nunca impressa) x COM etiqueta (já impressa mas não girou).
        var encalhadoSemIds = await baseEncalhado.Where(p => p.EtiquetaImpressaEm == null)
            .Select(p => p.Id).ToListAsync(ct);
        var encalhadoComIds = await baseEncalhado.Where(p => p.EtiquetaImpressaEm != null)
            .Select(p => p.Id).ToListAsync(ct);

        // Saldo POR LOJA desses encalhados (reconstruído das movimentações, como o posicao-por-loja)
        // → permite atribuir/quebrar por loja. Só saldo > 0 conta.
        var encalhadoTodosIds = encalhadoSemIds.Concat(encalhadoComIds).ToList();
        var encalhadoSaldoTodos = (await db.MovimentacoesEstoque.AsNoTracking()
            .Where(m => m.EmpresaId == empresaId && encalhadoTodosIds.Contains(m.ProdutoId))
            .GroupBy(m => new { m.LocalEstoqueId, m.ProdutoId })
            .Select(g => new
            {
                g.Key.LocalEstoqueId,
                g.Key.ProdutoId,
                Saldo = g.Sum(m =>
                    m.Tipo == Sistema.Domain.Estoque.Entities.TipoMovimentacao.Entrada
                    || m.Tipo == Sistema.Domain.Estoque.Entities.TipoMovimentacao.AjustePositivo
                    || m.Tipo == Sistema.Domain.Estoque.Entities.TipoMovimentacao.Devolucao ? m.Quantidade
                  : m.Tipo == Sistema.Domain.Estoque.Entities.TipoMovimentacao.Saida
                    || m.Tipo == Sistema.Domain.Estoque.Entities.TipoMovimentacao.AjusteNegativo ? -m.Quantidade
                  : m.Tipo == Sistema.Domain.Estoque.Entities.TipoMovimentacao.Transferencia
                    && m.DocumentoOrigem != null && m.DocumentoOrigem.StartsWith("TRANSF<-") ? m.Quantidade
                  : m.Tipo == Sistema.Domain.Estoque.Entities.TipoMovimentacao.Transferencia ? -m.Quantidade
                  : 0m)
            }).ToListAsync(ct))
            .Where(x => x.Saldo > 0).ToList();
        var encalhadoSemSet = encalhadoSemIds.ToHashSet();
        // SEM etiqueta atribuível (usado no card e na quebra por loja abaixo).
        var encalhadoSaldoLoja = encalhadoSaldoTodos.Where(x => encalhadoSemSet.Contains(x.ProdutoId)).ToList();

        // Contagem dos cards (Opção B): só os ATRIBUÍVEIS a alguma loja (saldo reconstruído > 0).
        // Usuário de loja vê a sua loja; admin vê a soma das lojas (produtos distintos com saldo).
        var encalhadoSemEtiqueta = lojaUsuario is Guid ljEnc
            ? encalhadoSaldoLoja.Where(x => x.LocalEstoqueId == ljEnc).Select(x => x.ProdutoId).Distinct().Count()
            : encalhadoSaldoLoja.Select(x => x.ProdutoId).Distinct().Count();
        // "Encalhados COM etiqueta" NÃO é mais alerta do sininho: ao imprimir a etiqueta o produto
        // sai de vez da notificação (decisão do gestor 18/11/2026). O acompanhamento de "etiquetado
        // mas não girou" continua no filtro da tela de Produtos (?encalhados=com).

        var contasVencidas = ehGestao ? await db.LancamentosFinanceiros.CountAsync(l =>
            l.EmpresaId == empresaId && l.Tipo == TipoLancamento.ContaPagar
            && l.Status == StatusLancamento.EmAberto && l.DataVencimento < hoje, ct) : 0;

        var validadeProxima = await db.Lotes.CountAsync(l =>
            l.EmpresaId == empresaId && l.Quantidade > 0
            && (lojaUsuario == null || l.LocalEstoqueId == lojaUsuario.Value)
            && l.DataValidade != null && l.DataValidade >= hoje && l.DataValidade <= limiteValidade, ct);

        // Validade/lote pendente de lançamento: nota JÁ recebida (Processada) com item que
        // controla validade e ainda SEM lote. O atendente vê a da SUA loja (precisa lançar);
        // o gestor vê de todas. Cobra o lançamento assim que o produto chega.
        // Início do controle de validade pendente: notas de jul/2026 e anteriores são
        // backlog antigo e ficam de fora (decisão do gestor).
        var corteValidade = hoje.AddDays(-90);
        if (corteValidade < InicioControleValidade) corteValidade = InicioControleValidade;
        var validadePendente = await db.EntradasNFe.CountAsync(e =>
            e.EmpresaId == empresaId && e.Status == StatusEntradaNFe.Processada
            && !e.ValidadePendenteIgnorada
            && e.DataEmissao >= corteValidade
            && (lojaUsuario == null || e.LocalEstoqueId == lojaUsuario.Value)
            && e.Itens.Any(i => i.LoteId == null && i.ProdutoId != null
                && db.Produtos.Any(p => p.Id == i.ProdutoId && p.ControlarValidade)), ct);

        // Entradas de NF-e processadas SEM Ordem de Compra vinculada (esqueceram de vincular na
        // escrituração). Não é atendente; ignora as dispensadas e as notas antigas (jul/2026).
        var entradaSemOc = ehAtendente ? 0 : await db.EntradasNFe.CountAsync(e =>
            e.EmpresaId == empresaId && e.Status == StatusEntradaNFe.Processada
            && !e.VinculoOcIgnorado && e.DataEmissao >= corteValidade
            && (lojaUsuario == null || e.LocalEstoqueId == lojaUsuario.Value)
            && e.PedidoCompraId == null
            && !db.EntradasNFePedidos.Any(v => v.EntradaNFeId == e.Id), ct);

        // Requisições de compra abertas → o gestor precisa gerar os pedidos.
        var ehAdminGerente = User.IsInRole("Administrador") || User.IsInRole("Gerente");
        var requisicoesAbertas = ehAdminGerente ? await db.RequisicoesCompra.CountAsync(r =>
            r.EmpresaId == empresaId && r.Status == StatusRequisicaoCompra.Aberta, ct) : 0;

        // Concorrente mais barato que nós (gestão): produtos em que o menor preço de concorrente ganha.
        var concorrenteMaisBarato = ehAtendente ? 0 : await ContarConcorrenteMaisBaratoAsync(empresaId, ct);

        // ── Detalhamento POR LOJA (só admin/sem loja): para cobrar a unidade certa. ──
        List<object> etiquetaPorLoja = new(), validadePorLoja = new(), validadePendPorLoja = new(), encalhadoSemPorLoja = new();
        if (!ehAtendente && lojaUsuario == null)
        {
            var lojas = await db.LocaisEstoque.Where(l => l.EmpresaId == empresaId)
                .Select(l => new { l.Id, l.Nome }).ToListAsync(ct);
            string NomeLoja(Guid id) => lojas.FirstOrDefault(l => l.Id == id)?.Nome ?? "Sem loja";

            // Etiqueta: pendente por loja (vende em 90d + ainda não reimprimiu desde a mudança).
            var desat = await db.Produtos.Where(p => p.EmpresaId == empresaId && p.Ativo && p.EtiquetaDesatualizada)
                .Select(p => new { p.Id, p.PrecoAtualizadoEm }).ToListAsync(ct);
            if (desat.Count > 0)
            {
                var ids = desat.Select(x => x.Id).ToList();
                var desde90 = hoje.AddDays(-90);
                var vendas = (await (from iv in db.Set<ItemVenda>()
                                     join v in db.Set<Venda>() on iv.VendaId equals v.Id
                                     where ids.Contains(iv.ProdutoId) && v.DataHora >= desde90
                                     select new { iv.ProdutoId, v.LocalEstoqueId }).Distinct().ToListAsync(ct))
                             .ToLookup(x => x.LocalEstoqueId, x => x.ProdutoId);
                // Saldo por (loja, produto) desses desatualizados → loja que TEM o produto também conta.
                var saldoDesat = (await db.MovimentacoesEstoque.AsNoTracking()
                    .Where(m => m.EmpresaId == empresaId && ids.Contains(m.ProdutoId))
                    .GroupBy(m => new { m.LocalEstoqueId, m.ProdutoId })
                    .Select(g => new { g.Key.LocalEstoqueId, g.Key.ProdutoId, Saldo = g.Sum(m =>
                        m.Tipo == Sistema.Domain.Estoque.Entities.TipoMovimentacao.Entrada
                        || m.Tipo == Sistema.Domain.Estoque.Entities.TipoMovimentacao.AjustePositivo
                        || m.Tipo == Sistema.Domain.Estoque.Entities.TipoMovimentacao.Devolucao ? m.Quantidade
                      : m.Tipo == Sistema.Domain.Estoque.Entities.TipoMovimentacao.Saida
                        || m.Tipo == Sistema.Domain.Estoque.Entities.TipoMovimentacao.AjusteNegativo ? -m.Quantidade
                      : m.Tipo == Sistema.Domain.Estoque.Entities.TipoMovimentacao.Transferencia
                        && m.DocumentoOrigem != null && m.DocumentoOrigem.StartsWith("TRANSF<-") ? m.Quantidade
                      : m.Tipo == Sistema.Domain.Estoque.Entities.TipoMovimentacao.Transferencia ? -m.Quantidade : 0m) })
                    .ToListAsync(ct)).Where(x => x.Saldo > 0)
                    .ToLookup(x => x.LocalEstoqueId, x => x.ProdutoId);
                var impr = await db.EtiquetasImpressasLoja.Where(e => ids.Contains(e.ProdutoId)).ToListAsync(ct);
                foreach (var lj in lojas)
                {
                    var vendidosLj = vendas[lj.Id].ToHashSet();
                    var comSaldoLj = saldoDesat[lj.Id].ToHashSet();
                    var impLj = impr.Where(e => e.LocalEstoqueId == lj.Id).ToDictionary(e => e.ProdutoId, e => e.ImpressaEm);
                    var qt = desat.Count(x => (vendidosLj.Contains(x.Id) || comSaldoLj.Contains(x.Id))
                        && !(impLj.TryGetValue(x.Id, out var im) && (x.PrecoAtualizadoEm == null || im >= x.PrecoAtualizadoEm)));
                    if (qt > 0) etiquetaPorLoja.Add(new { loja = lj.Nome, quantidade = qt });
                }
            }

            // Validade próxima (lotes) por loja.
            foreach (var g in await db.Lotes.Where(l => l.EmpresaId == empresaId && l.Quantidade > 0
                        && l.DataValidade != null && l.DataValidade >= hoje && l.DataValidade <= limiteValidade)
                    .GroupBy(l => l.LocalEstoqueId).Select(g => new { g.Key, Qtd = g.Count() }).ToListAsync(ct))
                validadePorLoja.Add(new { loja = NomeLoja(g.Key), quantidade = g.Qtd });

            // Validade/lote pendente de lançamento por loja.
            foreach (var g in await db.EntradasNFe.Where(e => e.EmpresaId == empresaId
                        && e.Status == StatusEntradaNFe.Processada && !e.ValidadePendenteIgnorada
                        && e.DataEmissao >= corteValidade
                        && e.Itens.Any(i => i.LoteId == null && i.ProdutoId != null
                            && db.Produtos.Any(p => p.Id == i.ProdutoId && p.ControlarValidade)))
                    .GroupBy(e => e.LocalEstoqueId).Select(g => new { g.Key, Qtd = g.Count() }).ToListAsync(ct))
                validadePendPorLoja.Add(new { loja = NomeLoja(g.Key), quantidade = g.Qtd });

            // Encalhados SEM etiqueta por loja (pela loja onde o produto tem saldo).
            foreach (var g in encalhadoSaldoLoja.GroupBy(x => x.LocalEstoqueId)
                        .Select(g => new { Loja = g.Key, Qtd = g.Select(x => x.ProdutoId).Distinct().Count() }))
                encalhadoSemPorLoja.Add(new { loja = NomeLoja(g.Loja), quantidade = g.Qtd });
        }

        var itens = new List<object>();
        if (etiquetas > 0) itens.Add(new
        {
            tipo = "etiqueta", quantidade = etiquetas, cor = "warning", icone = "mdi-tag-remove-outline",
            titulo = "Etiquetas desatualizadas",
            texto = $"{etiquetas} produto(s) com preço alterado — reimprima a etiqueta.",
            rota = "/estoque/produtos", porLoja = etiquetaPorLoja
        });
        if (estoqueBaixo > 0) itens.Add(new
        {
            tipo = "estoque", quantidade = estoqueBaixo, cor = "error", icone = "mdi-package-variant-remove",
            titulo = "Estoque abaixo do mínimo",
            texto = $"{estoqueBaixo} produto(s) no ou abaixo do estoque mínimo.",
            rota = "/estoque/posicao"
        });
        if (encalhadoSemEtiqueta > 0) itens.Add(new
        {
            tipo = "encalhado-sem-etiqueta", quantidade = encalhadoSemEtiqueta, cor = "red-darken-2", icone = "mdi-tag-off-outline",
            titulo = "Encalhados SEM etiqueta",
            texto = $"{encalhadoSemEtiqueta} produto(s) que nunca venderam e nunca tiveram etiqueta impressa — etiquetar/expor.",
            rota = "/estoque/produtos?encalhados=sem", porLoja = encalhadoSemPorLoja
        });
        if (validadeProxima > 0) itens.Add(new
        {
            tipo = "validade", quantidade = validadeProxima, cor = "orange", icone = "mdi-calendar-alert",
            titulo = "Validade próxima",
            texto = $"{validadeProxima} lote(s) vencendo em até 15 dias.",
            rota = "/estoque/validade", porLoja = validadePorLoja
        });
        if (contasVencidas > 0) itens.Add(new
        {
            tipo = "contas", quantidade = contasVencidas, cor = "red-darken-1", icone = "mdi-cash-clock",
            titulo = "Contas a pagar vencidas",
            texto = $"{contasVencidas} conta(s) a pagar em atraso.",
            rota = "/financeiro/contas-pagar?vencidas=1"
        });

        if (validadePendente > 0) itens.Add(new
        {
            tipo = "validade-pendente", quantidade = validadePendente, cor = "deep-orange", icone = "mdi-clipboard-alert-outline",
            titulo = "Validade/lote pendente",
            texto = $"{validadePendente} nota(s) recebida(s) sem validade/lote lançado.",
            rota = "/estoque/validade?pendentes=1", porLoja = validadePendPorLoja
        });
        if (entradaSemOc > 0) itens.Add(new
        {
            tipo = "entrada-sem-oc", quantidade = entradaSemOc, cor = "brown", icone = "mdi-file-link-outline",
            titulo = "Entrada sem Ordem de Compra",
            texto = $"{entradaSemOc} nota(s) escriturada(s) sem OC vinculada — vincule ou dispense.",
            rota = "/fiscal?aba=entradas&semOc=1"
        });
        if (requisicoesAbertas > 0) itens.Add(new
        {
            tipo = "requisicao", quantidade = requisicoesAbertas, cor = "indigo", icone = "mdi-clipboard-list-outline",
            titulo = "Requisições de compra abertas",
            texto = $"{requisicoesAbertas} requisição(ões) aguardando você gerar o pedido de compra.",
            rota = "/compras/requisicoes"
        });
        if (concorrenteMaisBarato > 0) itens.Add(new
        {
            tipo = "concorrencia", quantidade = concorrenteMaisBarato, cor = "deep-purple", icone = "mdi-tag-arrow-down",
            titulo = "Concorrente mais barato que nós",
            texto = $"{concorrenteMaisBarato} produto(s) com concorrente abaixo do nosso preço.",
            rota = "/concorrencia"
        });

        // Pendências do RH (férias vencendo, experiência, rescisão) — só gestão
        if (User.IsInRole("Administrador") || User.IsInRole("Gerente"))
        {
            try
            {
                var rh = (await Sistema.API.Controllers.Equipe.RhController.Calcular(db, empresaId, ct))
                    .Where(p => p.Nivel is "vencida" or "urgente").ToList();
                if (rh.Count > 0) itens.Add(new
                {
                    tipo = "rh", quantidade = rh.Count, cor = rh.Any(p => p.Nivel == "vencida") ? "red-darken-2" : "amber-darken-3",
                    icone = "mdi-account-alert-outline", titulo = "Pendências do RH",
                    texto = string.Join(" · ", rh.Take(3).Select(p => $"{p.Nome.Split(' ')[0]}: {p.Titulo}")),
                    rota = "/equipe/pendencias"
                });
            }
            catch { /* não derruba o sininho */ }
        }

        // Premiação do mês passado disponível (para o colaborador avaliado): avisa que a apuração
        // fechou e ele já pode conferir o próprio desempenho e prêmio em "Meu Desempenho".
        var usuarioId = Guid.TryParse(User.FindFirst("sub")?.Value
            ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var uid) ? uid : Guid.Empty;
        if (usuarioId != Guid.Empty)
        {
            var mesRef = new DateTime(hoje.Year, hoje.Month, 1).AddMonths(-1);
            var temPremiacao = await db.ApuracoesPremiacao.AnyAsync(a => a.EmpresaId == empresaId
                && a.ColaboradorId == usuarioId && a.Ano == mesRef.Year && a.Mes == mesRef.Month, ct);
            if (temPremiacao)
            {
                string[] meses = { "", "janeiro", "fevereiro", "março", "abril", "maio", "junho",
                    "julho", "agosto", "setembro", "outubro", "novembro", "dezembro" };
                itens.Add(new
                {
                    tipo = "premiacao", quantidade = 1, cor = "amber-darken-2", icone = "mdi-medal-outline",
                    titulo = "Premiação disponível",
                    texto = $"A apuração de {meses[mesRef.Month]}/{mesRef.Year} fechou — confira seu desempenho e prêmio.",
                    rota = $"/desempenho/meu?ano={mesRef.Year}&mes={mesRef.Month}"
                });
            }
        }

        return Ok(new { total = itens.Count, itens });
    }

    /// <summary>Conta produtos em que o menor preço (última coleta) de um concorrente ativo fica
    /// abaixo do nosso, normalizando por base (granel R$/kg, senão R$/un).</summary>
    private async Task<int> ContarConcorrenteMaisBaratoAsync(Guid empresaId, CancellationToken ct)
    {
        var raw = await db.PrecosConcorrente.AsNoTracking()
            .Join(db.Concorrentes, x => x.ConcorrenteId, c => c.Id, (x, c) => new { x, c })
            .Where(z => z.c.EmpresaId == empresaId && z.c.Ativo && z.x.ProdutoId != null)
            .Select(z => new { z.x.ProdutoId, z.x.ConcorrenteId, z.x.Preco, z.x.Unidade, z.x.DataColeta })
            .ToListAsync(ct);
        if (raw.Count == 0) return 0;

        var ultimos = raw
            .GroupBy(p => new { p.ProdutoId, p.ConcorrenteId })
            .Select(g => g.OrderByDescending(x => x.DataColeta).First())
            .ToList();

        var produtoIds = ultimos.Select(p => p.ProdutoId!.Value).Distinct().ToList();
        var produtos = await db.Produtos.AsNoTracking()
            .Where(x => produtoIds.Contains(x.Id))
            .Select(x => new { x.Id, x.PrecoVenda, porPeso = x.ProdutoBalanca || x.VendidoFracionado })
            .ToDictionaryAsync(x => x.Id, ct);

        var total = 0;
        foreach (var g in ultimos.GroupBy(p => p.ProdutoId!.Value))
        {
            if (!produtos.TryGetValue(g.Key, out var prod) || prod.PrecoVenda <= 0) continue;
            var (_, nosso) = NormalizarPreco(prod.PrecoVenda, prod.porPeso ? "kg" : "un", prod.porPeso);
            var menor = g.Select(x => NormalizarPreco(x.Preco, x.Unidade, prod.porPeso).precoBase).Min();
            if (menor < nosso) total++;
        }
        return total;
    }

    // Normaliza um preço para a base (granel R$/kg, senão R$/un).
    private static (string unidadeBase, decimal precoBase) NormalizarPreco(decimal preco, string? unidade, bool porPeso)
    {
        var u = (unidade ?? "").Trim().ToLowerInvariant();
        if (porPeso)
            return ("kg", u switch { "kg" => preco, "100g" => preco * 10m, "g" => preco * 1000m, _ => preco });
        return ("un", u == "dz" ? Math.Round(preco / 12m, 2) : preco);
    }
}
