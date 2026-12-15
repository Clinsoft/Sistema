using MediatR;
using Microsoft.EntityFrameworkCore;
using Sistema.Domain.Cadastros.Entities;
using Sistema.Domain.Compras.Entities;
using Sistema.Domain.Crediario.Entities;
using Sistema.Domain.Estoque.Entities;
using Sistema.Domain.Contabilidade.Entities;
using Sistema.Domain.Financeiro.Entities;
using Sistema.Domain.Fiscal.Entities;
using Sistema.Domain.Marketing.Entities;
using Sistema.Domain.Shared.Primitives;
using Sistema.Domain.Vendas.Entities;
using Sistema.Domain.WhatsApp.Entities;
using System.Reflection;
using Sistema.Domain.Auditoria.Entities;
using Sistema.Domain.Shared.Interfaces;

namespace Sistema.Infrastructure.Data;

public class SistemaDbContext(DbContextOptions<SistemaDbContext> options, IMediator? mediator = null,
    ICurrentUser? currentUser = null) : DbContext(options)
{
    // Auditoria
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // Assinaturas (SaaS)
    public DbSet<Sistema.Domain.Assinaturas.Assinatura> Assinaturas => Set<Sistema.Domain.Assinaturas.Assinatura>();

    // Cadastros
    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Fornecedor> Fornecedores => Set<Fornecedor>();

    // Estoque
    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Marca> Marcas => Set<Marca>();
    public DbSet<ComponenteComposicao> ComponentesComposicao => Set<ComponenteComposicao>();
    public DbSet<UnidadeMedida> UnidadesMedida => Set<UnidadeMedida>();
    public DbSet<LocalEstoque> LocaisEstoque => Set<LocalEstoque>();
    public DbSet<Produto> Produtos => Set<Produto>();
    public DbSet<Concorrente> Concorrentes => Set<Concorrente>();
    public DbSet<PrecoConcorrente> PrecosConcorrente => Set<PrecoConcorrente>();
    public DbSet<TokenIntegracao> TokensIntegracao => Set<TokenIntegracao>();
    public DbSet<LogExclusaoProduto> LogsExclusaoProduto => Set<LogExclusaoProduto>();
    public DbSet<ProdutoEmbalagem> ProdutosEmbalagem => Set<ProdutoEmbalagem>();
    public DbSet<AlimentoTaco> AlimentosTaco => Set<AlimentoTaco>();
    public DbSet<Lote> Lotes => Set<Lote>();
    public DbSet<MovimentacaoEstoque> MovimentacoesEstoque => Set<MovimentacaoEstoque>();
    public DbSet<EtiquetaImpressaLoja> EtiquetasImpressasLoja => Set<EtiquetaImpressaLoja>();
    public DbSet<Sistema.Domain.Compras.Entities.RecebimentoMercadoria> RecebimentosMercadoria => Set<Sistema.Domain.Compras.Entities.RecebimentoMercadoria>();
    public DbSet<TabelaNutricional> TabelasNutricionais => Set<TabelaNutricional>();
    public DbSet<ReceitaProduto> ReceitasProduto => Set<ReceitaProduto>();
    public DbSet<SugestaoProduto> SugestoesProduto => Set<SugestaoProduto>();
    public DbSet<QrCodeProduto> QrCodesProduto => Set<QrCodeProduto>();

    // Vendas
    public DbSet<Venda> Vendas => Set<Venda>();
    public DbSet<ItemVenda> ItensVenda => Set<ItemVenda>();
    public DbSet<PagamentoVenda> PagamentosVenda => Set<PagamentoVenda>();
    public DbSet<PDVSessao> PDVSessoes => Set<PDVSessao>();
    public DbSet<OperacaoCaixa> OperacoesCaixa => Set<OperacaoCaixa>();
    public DbSet<MetaVendaMensal> MetasVendaMensal => Set<MetaVendaMensal>();
    public DbSet<DevolucaoVenda> DevolucoesVenda => Set<DevolucaoVenda>();
    public DbSet<ItemDevolucao> ItensDevolucoesVenda => Set<ItemDevolucao>();

    // Compras
    public DbSet<PedidoCompra> PedidosCompra => Set<PedidoCompra>();
    public DbSet<ItemPedidoCompra> ItensPedidoCompra => Set<ItemPedidoCompra>();
    public DbSet<RequisicaoCompra> RequisicoesCompra => Set<RequisicaoCompra>();
    public DbSet<ItemRequisicaoCompra> ItensRequisicaoCompra => Set<ItemRequisicaoCompra>();

    // Crediário
    public DbSet<Crediario> Crediarios => Set<Crediario>();
    public DbSet<ParcelaCrediario> ParcelasCrediario => Set<ParcelaCrediario>();
    public DbSet<RenegociacaoCrediario> RenegociacoesCrediario => Set<RenegociacaoCrediario>();

    // Ajuda / Tutoriais
    public DbSet<Sistema.Domain.Ajuda.Entities.Tutorial> Tutoriais => Set<Sistema.Domain.Ajuda.Entities.Tutorial>();
    public DbSet<Sistema.Domain.Equipe.Entities.EscalaDia> EscalasDia => Set<Sistema.Domain.Equipe.Entities.EscalaDia>();
    public DbSet<Sistema.Domain.Equipe.Entities.FeriasColaborador> FeriasColaborador => Set<Sistema.Domain.Equipe.Entities.FeriasColaborador>();
    public DbSet<Sistema.Domain.Equipe.Entities.Advertencia> Advertencias => Set<Sistema.Domain.Equipe.Entities.Advertencia>();
    public DbSet<Sistema.Domain.Equipe.Entities.RegistroRh> RegistrosRh => Set<Sistema.Domain.Equipe.Entities.RegistroRh>();
    public DbSet<Sistema.Domain.Equipe.Entities.FichaColaborador> FichasColaborador => Set<Sistema.Domain.Equipe.Entities.FichaColaborador>();
    public DbSet<Sistema.Domain.Equipe.Entities.DocumentoEmpresa> DocumentosEmpresa => Set<Sistema.Domain.Equipe.Entities.DocumentoEmpresa>();
    public DbSet<Sistema.Domain.Equipe.Entities.FormularioRh> FormulariosRh => Set<Sistema.Domain.Equipe.Entities.FormularioRh>();
    public DbSet<Sistema.Domain.Equipe.Entities.PesquisaClima> PesquisasClima => Set<Sistema.Domain.Equipe.Entities.PesquisaClima>();
    public DbSet<Sistema.Domain.Equipe.Entities.ClimaParticipacao> ClimaParticipacoes => Set<Sistema.Domain.Equipe.Entities.ClimaParticipacao>();
    public DbSet<Sistema.Domain.Equipe.Entities.TerminalPonto> TerminaisPonto => Set<Sistema.Domain.Equipe.Entities.TerminalPonto>();
    public DbSet<Sistema.Domain.Equipe.Entities.MarcacaoPonto> MarcacoesPonto => Set<Sistema.Domain.Equipe.Entities.MarcacaoPonto>();
    public DbSet<Sistema.Domain.Equipe.Entities.AjustePonto> AjustesPonto => Set<Sistema.Domain.Equipe.Entities.AjustePonto>();
    public DbSet<Sistema.Domain.Equipe.Entities.EspelhoPontoAceite> EspelhosPontoAceite => Set<Sistema.Domain.Equipe.Entities.EspelhoPontoAceite>();
    public DbSet<Sistema.Domain.Equipe.Entities.PinPonto> PinsPonto => Set<Sistema.Domain.Equipe.Entities.PinPonto>();
    public DbSet<Sistema.Domain.Equipe.Entities.Feriado> Feriados => Set<Sistema.Domain.Equipe.Entities.Feriado>();
    public DbSet<Sistema.Domain.Equipe.Entities.FeriadoTrabalhado> FeriadosTrabalhados => Set<Sistema.Domain.Equipe.Entities.FeriadoTrabalhado>();
    public DbSet<Sistema.Domain.Equipe.Entities.Holerite> Holerites => Set<Sistema.Domain.Equipe.Entities.Holerite>();
    public DbSet<Sistema.Domain.Equipe.Entities.Comunicado> Comunicados => Set<Sistema.Domain.Equipe.Entities.Comunicado>();
    public DbSet<Sistema.Domain.Equipe.Entities.ComunicadoCiencia> ComunicadosCiencia => Set<Sistema.Domain.Equipe.Entities.ComunicadoCiencia>();
    public DbSet<Sistema.Domain.Equipe.Entities.PedidoFerias> PedidosFerias => Set<Sistema.Domain.Equipe.Entities.PedidoFerias>();
    public DbSet<Sistema.Domain.Equipe.Entities.ChecklistDesligamento> ChecklistsDesligamento => Set<Sistema.Domain.Equipe.Entities.ChecklistDesligamento>();
    public DbSet<Sistema.Domain.Equipe.Entities.AcidenteTrabalho> AcidentesTrabalho => Set<Sistema.Domain.Equipe.Entities.AcidenteTrabalho>();
    public DbSet<Sistema.Domain.Equipe.Entities.EscalaTarefaSemana> EscalasTarefaSemana => Set<Sistema.Domain.Equipe.Entities.EscalaTarefaSemana>();
    public DbSet<Sistema.Domain.Equipe.Entities.ChecklistDia> ChecklistsDia => Set<Sistema.Domain.Equipe.Entities.ChecklistDia>();
    public DbSet<Sistema.Domain.Equipe.Entities.EscalaAceite> EscalaAceites => Set<Sistema.Domain.Equipe.Entities.EscalaAceite>();
    public DbSet<Sistema.Domain.Equipe.Entities.AdmissaoProcesso> AdmissoesProcesso => Set<Sistema.Domain.Equipe.Entities.AdmissaoProcesso>();
    public DbSet<Sistema.Domain.Equipe.Entities.AdmissaoDocumento> AdmissoesDocumento => Set<Sistema.Domain.Equipe.Entities.AdmissaoDocumento>();

    // WhatsApp
    public DbSet<CatalogoWhatsApp> CatalogosWhatsApp => Set<CatalogoWhatsApp>();
    public DbSet<ItemCatalogo> ItensCatalogo => Set<ItemCatalogo>();
    public DbSet<PedidoWhatsApp> PedidosWhatsApp => Set<PedidoWhatsApp>();
    public DbSet<ItemPedidoWhatsApp> ItensPedidoWhatsApp => Set<ItemPedidoWhatsApp>();

    // Financeiro
    public DbSet<CategoriaFinanceira> CategoriasFinanceiras => Set<CategoriaFinanceira>();
    public DbSet<ContaBancaria> ContasBancarias => Set<ContaBancaria>();
    public DbSet<LancamentoFinanceiro> LancamentosFinanceiros => Set<LancamentoFinanceiro>();
    public DbSet<MovimentacaoBancaria> MovimentacoesBancarias => Set<MovimentacaoBancaria>();
    public DbSet<CustoFixo> CustosFixos => Set<CustoFixo>();
    public DbSet<Financiamento> Financiamentos => Set<Financiamento>();
    public DbSet<OperadoraCartao> OperadorasCartao => Set<OperadoraCartao>();
    public DbSet<RecebivelCartao> ReceiveisCartao => Set<RecebivelCartao>();

    // Contabilidade
    public DbSet<ContaContabil> PlanoContas => Set<ContaContabil>();
    public DbSet<LancamentoContabil> LancamentosContabeis => Set<LancamentoContabil>();
    public DbSet<PartidaContabil> PartidasContabeis => Set<PartidaContabil>();
    public DbSet<Contador> Contadores => Set<Contador>();

    // Fiscal
    public DbSet<NotaFiscal> NotasFiscais => Set<NotaFiscal>();
    public DbSet<ItemNotaFiscal> ItensNotaFiscal => Set<ItemNotaFiscal>();
    public DbSet<ConfiguracaoFiscal> ConfiguracoesFiscais => Set<ConfiguracaoFiscal>();
    public DbSet<NotaFiscalRecebida> NotasFiscaisRecebidas => Set<NotaFiscalRecebida>();
    public DbSet<EntradaNFe> EntradasNFe => Set<EntradaNFe>();
    public DbSet<ItemEntradaNFe> ItensEntradaNFe => Set<ItemEntradaNFe>();
    public DbSet<EntradaNFePedido> EntradasNFePedidos => Set<EntradaNFePedido>();

    // Marketing
    public DbSet<TemplateMarketing> TemplatesMarketing => Set<TemplateMarketing>();
    public DbSet<ArteMarketing> ArtesMarketing => Set<ArteMarketing>();
    public DbSet<AgendamentoPublicacao> AgendamentosPublicacao => Set<AgendamentoPublicacao>();
    public DbSet<Promocao> Promocoes => Set<Promocao>();
    public DbSet<CupomSorteio> CuponsSorteio => Set<CupomSorteio>();
    public DbSet<MembroClube> MembrosClube => Set<MembroClube>();
    public DbSet<MovimentoCashback> MovimentosCashback => Set<MovimentoCashback>();
    public DbSet<ConfiguracaoClube> ConfiguracoesClube => Set<ConfiguracaoClube>();
    public DbSet<ConfiguracaoValidade> ConfiguracoesValidade => Set<ConfiguracaoValidade>();
    public DbSet<ConfiguracaoEtiqueta> ConfiguracoesEtiqueta => Set<ConfiguracaoEtiqueta>();
    public DbSet<MaterialConsumo> MateriaisConsumo => Set<MaterialConsumo>();
    public DbSet<MovimentacaoMaterial> MovimentacoesMaterial => Set<MovimentacaoMaterial>();
    public DbSet<AtivoImobilizado> AtivosImobilizados => Set<AtivoImobilizado>();
    public DbSet<AlertaValidade> AlertasValidade => Set<AlertaValidade>();
    public DbSet<ConfiguracaoWhatsAppMensagem> ConfiguracoesWhatsAppMensagem => Set<ConfiguracaoWhatsAppMensagem>();
    public DbSet<TemplateWhatsAppMensagem> TemplatesWhatsAppMensagem => Set<TemplateWhatsAppMensagem>();
    public DbSet<HistoricoMensagemWhatsApp> HistoricosMensagensWhatsApp => Set<HistoricoMensagemWhatsApp>();
    public DbSet<MensagemWhatsApp> MensagensWhatsApp => Set<MensagemWhatsApp>();
    public DbSet<NumeroBloqueadoWhatsApp> NumerosBloqueadosWhatsApp => Set<NumeroBloqueadoWhatsApp>();

    public DbSet<Sistema.Domain.Financeiro.Entities.HistoricoFaturamentoLoja> HistoricoFaturamentoLoja => Set<Sistema.Domain.Financeiro.Entities.HistoricoFaturamentoLoja>();

    // Premiação por desempenho
    public DbSet<Sistema.Domain.Desempenho.Entities.ConfiguracaoPremiacao> ConfiguracoesPremiacao => Set<Sistema.Domain.Desempenho.Entities.ConfiguracaoPremiacao>();
    public DbSet<Sistema.Domain.Desempenho.Entities.MetaPremiacaoLoja> MetasPremiacaoLoja => Set<Sistema.Domain.Desempenho.Entities.MetaPremiacaoLoja>();
    public DbSet<Sistema.Domain.Desempenho.Entities.AvaliacaoDesempenhoSemanal> AvaliacoesDesempenho => Set<Sistema.Domain.Desempenho.Entities.AvaliacaoDesempenhoSemanal>();
    public DbSet<Sistema.Domain.Desempenho.Entities.ApuracaoMensalPremiacao> ApuracoesPremiacao => Set<Sistema.Domain.Desempenho.Entities.ApuracaoMensalPremiacao>();
    public DbSet<Sistema.Domain.Desempenho.Entities.AceiteTermoPremiacao> AceitesTermoPremiacao => Set<Sistema.Domain.Desempenho.Entities.AceiteTermoPremiacao>();
    public DbSet<Sistema.Domain.Desempenho.Entities.DemonstrativoArquivado> DemonstrativosArquivados => Set<Sistema.Domain.Desempenho.Entities.DemonstrativoArquivado>();
    public DbSet<Sistema.Domain.Desempenho.Entities.PenalidadeAtendimentoWhatsApp> PenalidadesAtendimentoWhatsApp => Set<Sistema.Domain.Desempenho.Entities.PenalidadeAtendimentoWhatsApp>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

        // Uma linha por produto+loja (upsert da reimpressão de etiqueta por unidade).
        modelBuilder.Entity<EtiquetaImpressaLoja>()
            .HasIndex(e => new { e.ProdutoId, e.LocalEstoqueId }).IsUnique();

        // Confirmação de recebimento físico: 1 linha por produto+loja (upsert no "Recebi").
        modelBuilder.Entity<Sistema.Domain.Compras.Entities.RecebimentoMercadoria>()
            .HasIndex(e => new { e.ProdutoId, e.LocalEstoqueId }).IsUnique();

        // Todas as entidades geram o Id no domínio (Entity: Id = Guid.NewGuid()).
        // Sem isto, o EF trata a chave Guid preenchida como "registro existente" e,
        // ao adicionar um filho novo a uma coleção rastreada (ex.: item de venda),
        // marca-o como Modified → UPDATE de 0 linhas (DbUpdateConcurrencyException).
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            var id = entity.FindProperty("Id");
            if (id is not null && id.ClrType == typeof(Guid) && entity.FindPrimaryKey()?.Properties.Count == 1)
                id.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;
        }

        // Fuso: CriadoEm/AtualizadoEm são sempre gravados em UTC (DateTime.UtcNow). Marcamos
        // Kind=Utc na leitura para o JSON serializar com 'Z' e o cliente converter ao horário
        // local automaticamente. Campos de operação (Venda.DataHora, PDV, NF…) continuam locais
        // (Kind=Unspecified) — não são tocados, pois os relatórios filtram por eles no horário local.
        var utc = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
            v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        var utcN = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime?, DateTime?>(
            v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
            foreach (var prop in entity.GetProperties())
                if (prop.Name is "CriadoEm" or "AtualizadoEm")
                {
                    if (prop.ClrType == typeof(DateTime)) prop.SetValueConverter(utc);
                    else if (prop.ClrType == typeof(DateTime?)) prop.SetValueConverter(utcN);
                }

        base.OnModelCreating(modelBuilder);
    }

    // Enquanto despacha domain events, os handlers chamam SaveChanges de novo (re-entrante).
    // Nesse caso NÃO persistimos ainda: as mudanças ficam no ChangeTracker e são gravadas
    // pelo SaveChanges EXTERNO, na MESMA operação atômica do agregado que gerou o evento.
    private bool _despachandoEventos;

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        // Chamada re-entrante (de dentro de um event handler): adia o commit para o save externo.
        // Assim a baixa de estoque (e demais efeitos) fica ATÔMICA com a venda — se qualquer
        // handler falhar, NADA é gravado (não sobra venda sem baixa, nem duplicata).
        if (_despachandoEventos)
            return 0;

        // Coleta os domain events e despacha ANTES de salvar: os handlers acrescentam suas
        // mudanças ao ChangeTracker, que serão persistidas no mesmo SaveChanges abaixo.
        var entitiesWithEvents = ChangeTracker.Entries<Entity>()
            .Select(e => e.Entity)
            .Where(e => e.DomainEvents.Count > 0)
            .ToList();

        if (mediator is not null && entitiesWithEvents.Count > 0)
        {
            _despachandoEventos = true;
            try
            {
                foreach (var entity in entitiesWithEvents)
                {
                    var events = entity.DomainEvents.ToList();
                    entity.ClearDomainEvents();
                    foreach (var domainEvent in events)
                        await mediator.Publish(domainEvent, cancellationToken);
                }
            }
            finally { _despachandoEventos = false; }
        }

        // AtualizadoEm (cobre também as entidades modificadas pelos handlers)
        foreach (var entry in ChangeTracker.Entries<Entity>())
        {
            if (entry.State == EntityState.Modified)
                entry.Entity.GetType().GetProperty("AtualizadoEm")
                    ?.SetValue(entry.Entity, DateTime.UtcNow);
        }

        // Coleta auditoria ANTES de salvar (para capturar também os excluídos)
        var auditorias = CapturarAuditoria();

        // UM único commit: agregado + efeitos dos handlers juntos (transação implícita do EF,
        // compatível com EnableRetryOnFailure).
        var result = await base.SaveChangesAsync(cancellationToken);

        // Persiste a auditoria num segundo save (não re-audita a própria AuditLog).
        // NUNCA pode quebrar a operação principal (que já foi salva acima).
        if (auditorias.Count > 0)
        {
            try
            {
                AuditLogs.AddRange(auditorias);
                await base.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                // Auditoria é best-effort: se falhar, descarta e segue (log p/ diagnóstico).
                Console.Error.WriteLine($"[AUDIT-ERRO] {ex.GetType().Name}: {ex.Message} | inner: {ex.InnerException?.Message}");
                foreach (var entry in ChangeTracker.Entries<AuditLog>().ToList())
                    entry.State = EntityState.Detached;
            }
        }

        return result;
    }

    // ── Auditoria automática ─────────────────────────────────────────────────
    // Entidades muito volumosas ou filhas — não geram log (evita ruído).
    private static readonly HashSet<string> AuditoriaIgnorar =
    [
        "AuditLog", "MovimentacaoEstoque", "ItemVenda", "PagamentoVenda",
        "ItemNotaFiscal", "PartidaContabil", "LancamentoContabil", "MovimentacaoBancaria",
        "ParcelaCrediario", "ItemPedidoWhatsApp", "MensagemWhatsApp"
    ];

    private List<AuditLog> CapturarAuditoria()
    {
        var agora = DateTime.UtcNow;
        var uid = currentUser?.UsuarioId;
        var nome = currentUser?.Nome;
        var emp = currentUser?.EmpresaId;
        var ip = currentUser?.Ip;
        var logs = new List<AuditLog>();

        foreach (var entry in ChangeTracker.Entries<Entity>())
        {
            var tipo = entry.Entity.GetType().Name;
            if (AuditoriaIgnorar.Contains(tipo)) continue;

            string acao;
            string? alteracoes = null;
            switch (entry.State)
            {
                case EntityState.Added: acao = "Inserir"; break;
                case EntityState.Deleted: acao = "Excluir"; break;
                case EntityState.Modified:
                    var campos = entry.Properties
                        .Where(p => p.IsModified && p.Metadata.Name is not ("AtualizadoEm" or "CriadoEm"))
                        .Select(p => p.Metadata.Name).ToList();
                    if (campos.Count == 0) continue;   // só timestamp mudou → ignora
                    acao = "Atualizar";
                    alteracoes = string.Join(", ", campos);
                    if (alteracoes.Length > 1000) alteracoes = alteracoes[..1000];
                    break;
                default: continue;
            }

            logs.Add(AuditLog.Criar(emp, uid, nome, acao, tipo,
                entry.Entity.Id.ToString(), Resumo(entry.Entity), alteracoes, agora, ip));
        }
        return logs;
    }

    private static string? Resumo(Entity e)
    {
        var t = e.GetType();
        foreach (var prop in new[] { "Nome", "Descricao", "NumeroLote", "Numero", "RazaoSocial", "Titulo", "Codigo" })
        {
            var val = t.GetProperty(prop)?.GetValue(e)?.ToString();
            if (!string.IsNullOrWhiteSpace(val)) return val.Length > 200 ? val[..200] : val;
        }
        return null;
    }
}
