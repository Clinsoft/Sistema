import { createRouter, createWebHashHistory } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import { useAssinaturaStore } from '@/stores/assinatura'

const router = createRouter({
  history: createWebHashHistory(),
  routes: [
    { path: '/setup', component: () => import('@/modules/auth/SetupView.vue'),
      meta: { publica: true } },

    { path: '/cadastro', component: () => import('@/modules/auth/SignupView.vue'),
      meta: { publica: true } },

    { path: '/login', component: () => import('@/modules/auth/LoginView.vue'),
      meta: { publica: true } },

    { path: '/trocar-senha', component: () => import('@/modules/auth/TrocarSenhaView.vue'),
      meta: { titulo: 'Criar senha' } },

    { path: '/', component: () => import('@/modules/dashboard/DashboardView.vue'),
      meta: { titulo: 'Dashboard' } },

    // PDV
    { path: '/pdv', component: () => import('@/modules/pdv/PDVView.vue'),
      meta: { titulo: 'PDV — Ponto de Venda' } },
    { path: '/pdv/vendas', component: () => import('@/modules/pdv/VendasView.vue'),
      meta: { titulo: 'Histórico de Vendas' } },
    { path: '/pdv/sessoes', component: () => import('@/modules/pdv/SessoesView.vue'),
      meta: { titulo: 'Sessões de Caixa' } },
    { path: '/pdv/devolucoes', component: () => import('@/modules/pdv/DevolucoesView.vue'),
      meta: { titulo: 'Devoluções de Venda' } },
    { path: '/pdv/entregas', component: () => import('@/modules/vendas/EntregasView.vue'),
      meta: { titulo: 'Entregas' } },

    // Estoque
    { path: '/estoque', component: () => import('@/modules/estoque/EstoqueView.vue'),
      meta: { titulo: 'Estoque' } },
    { path: '/estoque/produtos', component: () => import('@/modules/estoque/ProdutosView.vue'),
      meta: { titulo: 'Produtos' } },
    // Relatórios de Estoque unificados em uma tela com abas
    { path: '/estoque/relatorios', component: () => import('@/modules/estoque/RelatoriosEstoqueHubView.vue'),
      meta: { titulo: 'Relatórios de Estoque' } },
    { path: '/concorrencia', component: () => import('@/modules/concorrencia/ConcorrentesView.vue'),
      meta: { titulo: 'Concorrência' } },
    // Rotas antigas → abas do hub (mantém links existentes)
    { path: '/estoque/movimentacoes', redirect: '/estoque/relatorios?aba=movimentacoes' },
    { path: '/estoque/posicao', redirect: '/estoque/relatorios?aba=posicao' },
    { path: '/estoque/curva-abc', redirect: '/estoque/relatorios?aba=curva-abc' },
    { path: '/estoque/negativos', redirect: '/estoque/relatorios?aba=negativos' },
    { path: '/estoque/sugestao-compra', component: () => import('@/modules/estoque/SugestaoCompraView.vue'),
      meta: { titulo: 'Sugestão de Compra' } },
    { path: '/estoque/produtos-parados', redirect: '/estoque/relatorios?aba=produtos-parados' },
    { path: '/estoque/lotes', component: () => import('@/modules/estoque/LotesView.vue'),
      meta: { titulo: 'Lotes e Validades' } },
    { path: '/estoque/transferencias', component: () => import('@/modules/estoque/TransferenciasView.vue'),
      meta: { titulo: 'Transferências de Estoque' } },
    { path: '/estoque/ajuste', component: () => import('@/modules/estoque/AjusteEstoqueView.vue'),
      meta: { titulo: 'Ajuste de Estoque' } },
    { path: '/estoque/etiquetas', component: () => import('@/modules/estoque/EtiquetasView.vue'),
      meta: { titulo: 'Editor de Etiquetas' } },
    { path: '/estoque/balanca', component: () => import('@/modules/estoque/BalancaView.vue'),
      meta: { titulo: 'Exportação para Balança' } },
    { path: '/estoque/validade', component: () => import('@/modules/estoque/ValidadeView.vue'),
      meta: { titulo: 'Controle de Validade' } },
    { path: '/estoque/perdas-validade', redirect: '/estoque/relatorios?aba=perdas-validade' },
    { path: '/auditoria', component: () => import('@/modules/auditoria/AuditoriaView.vue'),
      meta: { titulo: 'Auditoria' } },
    { path: '/estoque/materiais', component: () => import('@/modules/estoque/MateriaisConsumoView.vue'),
      meta: { titulo: 'Materiais de Consumo' } },
    { path: '/estoque/ativos', component: () => import('@/modules/estoque/AtivosImobilizadosView.vue'),
      meta: { titulo: 'Ativo Imobilizado' } },
    { path: '/estoque/validade/config', component: () => import('@/modules/estoque/ValidadeConfigView.vue'),
      meta: { titulo: 'Configurações de Validade' } },
    { path: '/estoque/alterar-precos', component: () => import('@/modules/estoque/AlteracaoPrecosView.vue'),
      meta: { titulo: 'Alterar Preços' } },

    // Página pública (sem auth guard)
    { path: '/produto/:id', component: () => import('@/modules/publico/ProdutoPublicoView.vue'),
      meta: { publica: true, titulo: 'Produto' } },
    // Vitrine pública (e-commerce) — cliente monta o pedido; cai na loja escolhida
    { path: '/exame/:token', component: () => import('@/modules/publico/ExameDemissionalView.vue'),
      meta: { publica: true, titulo: 'Exame demissional' } },
    { path: '/admissao/:token', component: () => import('@/modules/publico/AdmissaoPublicaView.vue'),
      meta: { publica: true, titulo: 'Admissão' } },
    { path: '/loja/:empresaId', component: () => import('@/modules/publico/VitrineView.vue'),
      meta: { publica: true, titulo: 'Loja Online' } },

    // Compras
    { path: '/compras', component: () => import('@/modules/compras/ComprasView.vue'),
      meta: { titulo: 'Pedidos de Compra' } },
    { path: '/compras/cotacoes', component: () => import('@/modules/compras/CotacoesView.vue'),
      meta: { titulo: 'Comparador de Cotações' } },
    { path: '/compras/requisicoes', component: () => import('@/modules/compras/RequisicoesCompraView.vue'),
      meta: { titulo: 'Requisições de Compra' } },
    { path: '/tutoriais', component: () => import('@/modules/ajuda/TutoriaisView.vue'),
      meta: { titulo: 'Tutoriais' } },

    // Crediário
    { path: '/crediario', component: () => import('@/modules/crediario/CrediarioView.vue'),
      meta: { titulo: 'Crediário' } },

    // Financeiro
    { path: '/financeiro', component: () => import('@/modules/financeiro/FinanceiroView.vue'),
      meta: { titulo: 'Financeiro' } },
    { path: '/financeiro/contas-receber', component: () => import('@/modules/financeiro/ContasReceberView.vue'),
      meta: { titulo: 'Contas a Receber' } },
    { path: '/financeiro/contas-pagar', component: () => import('@/modules/financeiro/ContasPagarView.vue'),
      meta: { titulo: 'Contas a Pagar' } },
    { path: '/financeiro/dre', component: () => import('@/modules/financeiro/DreHubView.vue'),
      meta: { titulo: 'DRE — Demonstrativo de Resultados' } },
    // Rotas antigas → abas do hub de DRE (mantém links existentes funcionando)
    { path: '/financeiro/dre-mensal', redirect: '/financeiro/dre?aba=mensal' },
    { path: '/financeiro/dre-lojas', redirect: '/financeiro/dre?aba=lojas' },
    { path: '/desempenho/premiacao', component: () => import('@/modules/desempenho/PremiacaoView.vue'),
      meta: { titulo: 'Premiação por Desempenho' } },
    { path: '/desempenho/meu', component: () => import('@/modules/desempenho/MeuDesempenhoView.vue'),
      meta: { titulo: 'Meu Desempenho' } },
    { path: '/equipe/admissao', component: () => import('@/modules/equipe/AdmissaoView.vue'),
      meta: { titulo: 'Processo de Admissão' } },
    { path: '/equipe/escala', component: () => import('@/modules/equipe/EscalaView.vue'),
      meta: { titulo: 'Escala de Trabalho' } },
    { path: '/ponto', component: () => import('@/modules/equipe/PontoTerminalView.vue'),
      meta: { titulo: 'Terminal de Ponto' } },
    { path: '/equipe/ponto', component: () => import('@/modules/equipe/PontoGestaoView.vue'),
      meta: { titulo: 'Ponto' } },
    { path: '/equipe/documentos', component: () => import('@/modules/equipe/DocumentosEmpresaView.vue'),
      meta: { titulo: 'Documentos da Empresa' } },
    { path: '/equipe/avaliacoes', component: () => import('@/modules/equipe/AvaliacoesRhView.vue'),
      meta: { titulo: 'Avaliações e Pesquisas' } },
    { path: '/equipe/pasta', component: () => import('@/modules/equipe/PastaColaboradoraView.vue'),
      meta: { titulo: 'Pasta da Colaboradora' } },
    { path: '/equipe/advertencias', component: () => import('@/modules/equipe/AdvertenciasView.vue'),
      meta: { titulo: 'Advertências' } },
    { path: '/equipe/13-salario', component: () => import('@/modules/equipe/DecimoTerceiroView.vue'),
      meta: { titulo: '13º salário' } },
    { path: '/equipe/feriados', component: () => import('@/modules/equipe/FeriadosView.vue'),
      meta: { titulo: 'Feriados' } },
    { path: '/equipe/comunicacao', component: () => import('@/modules/equipe/ComunicacaoRhView.vue'),
      meta: { titulo: 'Holerites, Comunicados e Férias' } },
    { path: '/equipe/desligamentos', component: () => import('@/modules/equipe/DesligamentosView.vue'),
      meta: { titulo: 'Desligamentos' } },
    { path: '/equipe/acidentes', component: () => import('@/modules/equipe/AcidentesView.vue'),
      meta: { titulo: 'Acidentes de Trabalho' } },
    { path: '/equipe/indicadores', component: () => import('@/modules/equipe/IndicadoresRhView.vue'),
      meta: { titulo: 'Indicadores de RH' } },
    { path: '/meu-rh', component: () => import('@/modules/equipe/MeuRhView.vue'),
      meta: { titulo: 'Meu RH' } },
    { path: '/equipe/pendencias', component: () => import('@/modules/equipe/PendenciasRhView.vue'),
      meta: { titulo: 'Pendências do RH' } },
    { path: '/equipe/faltas', component: () => import('@/modules/equipe/FaltasAtestadosView.vue'),
      meta: { titulo: 'Faltas e Atestados' } },
    { path: '/desempenho/aceites', component: () => import('@/modules/desempenho/AceitesPremiacaoView.vue'),
      meta: { titulo: 'Aceites da Premiação' } },
    { path: '/relatorios/historico-faturamento', component: () => import('@/modules/relatorios/HistoricoFaturamentoView.vue'),
      meta: { titulo: 'Histórico de Faturamento' } },
    { path: '/financeiro/fluxo-caixa', component: () => import('@/modules/financeiro/FluxoCaixaView.vue'),
      meta: { titulo: 'Fluxo de Caixa' } },
    { path: '/financeiro/custos-fixos', component: () => import('@/modules/financeiro/CustosFixosView.vue'),
      meta: { titulo: 'Custos Fixos' } },
    { path: '/financeiro/operadoras-cartao', component: () => import('@/modules/financeiro/OperadorasCartaoView.vue'),
      meta: { titulo: 'Operadoras de Cartão' } },
    { path: '/financeiro/recebiveis-cartao', component: () => import('@/modules/financeiro/ReceiveisCartaoView.vue'),
      meta: { titulo: 'Recebíveis de Cartão' } },
    { path: '/financeiro/conciliacao-cartao', component: () => import('@/modules/financeiro/ConciliacaoCartaoView.vue'),
      meta: { titulo: 'Conciliação de Cartão' } },
    { path: '/financeiro/financiamentos', component: () => import('@/modules/financeiro/FinanciamentosView.vue'),
      meta: { titulo: 'Financiamentos' } },

    // Fiscal
    { path: '/fiscal', component: () => import('@/modules/fiscal/FiscalView.vue'),
      meta: { titulo: 'Documentos Fiscais' } },
    { path: '/fiscal/entradas/:id', component: () => import('@/modules/fiscal/EntradaNFeView.vue'),
      meta: { titulo: 'Escrituração de Entrada' } },
    { path: '/fiscal/cte-recebidos', component: () => import('@/modules/fiscal/CteRecebidosView.vue'),
      meta: { titulo: 'CT-e recebidos' } },

    // Contabilidade
    { path: '/contabilidade', component: () => import('@/modules/contabilidade/ContabilidadeView.vue'),
      meta: { titulo: 'Contabilidade' } },
    { path: '/contador', component: () => import('@/modules/contabilidade/PainelContadorView.vue'),
      meta: { publica: true, titulo: 'Painel do Contador' } },

    // WhatsApp
    { path: '/whatsapp', component: () => import('@/modules/whatsapp/WhatsAppView.vue'),
      meta: { titulo: 'Catálogo WhatsApp' } },

    // Marketing
    { path: '/marketing', component: () => import('@/modules/marketing/MarketingHubView.vue'),
      meta: { titulo: 'Marketing' } },
    // Rotas antigas → abas do hub
    { path: '/marketing/clube', redirect: '/marketing?aba=clube' },
    { path: '/marketing/promocoes', redirect: '/marketing?aba=promocoes' },

    // Cadastros
    { path: '/cadastros', component: () => import('@/modules/cadastros/CadastrosView.vue'),
      meta: { titulo: 'Cadastros' } },
    { path: '/cadastros/clientes', component: () => import('@/modules/cadastros/ClientesView.vue'),
      meta: { titulo: 'Clientes' } },
    { path: '/cadastros/fornecedores', component: () => import('@/modules/cadastros/FornecedoresView.vue'),
      meta: { titulo: 'Fornecedores' } },
    { path: '/cadastros/categorias', component: () => import('@/modules/cadastros/CategoriasView.vue'),
      meta: { titulo: 'Categorias de Produtos' } },
    { path: '/cadastros/marcas', component: () => import('@/modules/cadastros/MarcasView.vue'),
      meta: { titulo: 'Marcas de Produtos' } },
    { path: '/cadastros/unidades-medida', component: () => import('@/modules/cadastros/UnidadesMedidaView.vue'),
      meta: { titulo: 'Unidades de Medida' } },
    { path: '/cadastros/locais-estoque', component: () => import('@/modules/cadastros/LocaisEstoqueView.vue'),
      meta: { titulo: 'Locais de Estoque' } },
    { path: '/cadastros/colaboradores', component: () => import('@/modules/cadastros/ColaboradoresView.vue'),
      meta: { titulo: 'Colaboradores' } },

    // Relatórios
    { path: '/relatorios', component: () => import('@/modules/relatorios/RelatoriosView.vue'),
      meta: { titulo: 'Relatórios' } },
    { path: '/relatorios/comparativo-lojas', component: () => import('@/modules/relatorios/ComparativoLojasView.vue'),
      meta: { titulo: 'Comparativo entre Lojas' } },
    { path: '/relatorios/clientes-sumidos', component: () => import('@/modules/relatorios/ClientesSumidosView.vue'),
      meta: { titulo: 'Clientes Sumidos' } },
    { path: '/relatorios/rentabilidade-categoria', component: () => import('@/modules/relatorios/RentabilidadeCategoriaView.vue'),
      meta: { titulo: 'Rentabilidade por Categoria' } },
    // Projeção de Meta virou aba do hub de Planejamento
    { path: '/relatorios/projecao-meta', redirect: '/relatorios/planejamento-anual?aba=projecao' },
    { path: '/relatorios/resumo-dia', component: () => import('@/modules/relatorios/ResumoDiaView.vue'),
      meta: { titulo: 'Resumo do Dia' } },
    { path: '/relatorios/planejamento-anual', component: () => import('@/modules/relatorios/PlanejamentoHubView.vue'),
      meta: { titulo: 'Planejamento & Metas' } },
    { path: '/relatorios/materiais', component: () => import('@/modules/relatorios/RelatoriosMateriaisView.vue'),
      meta: { titulo: 'Relatórios de Materiais de Consumo' } },

    // Configurações
    { path: '/configuracoes', component: () => import('@/modules/configuracoes/ConfiguracoesView.vue'),
      meta: { titulo: 'Configurações' } },
    { path: '/configuracoes/filiais', component: () => import('@/modules/configuracoes/FiliaisView.vue'),
      meta: { titulo: 'Unidades / Filiais' } },
    { path: '/configuracoes/saude-jobs', component: () => import('@/modules/configuracoes/SaudeJobsView.vue'),
      meta: { titulo: 'Saúde dos Jobs' } },

    { path: '/assinatura', component: () => import('@/modules/assinatura/AssinaturaView.vue'),
      meta: { titulo: 'Minha Assinatura' } },

    { path: '/admin', component: () => import('@/modules/admin/AdminView.vue'),
      meta: { titulo: 'Administração (SaaS)' } },

    { path: '/:pathMatch(.*)*', redirect: '/' },
  ]
})

// Recursos exigidos por rota (gate por plano). Prefixo mais específico primeiro.
const GATES: { p: string; r: string }[] = [
  { p: '/compras/cotacoes', r: 'Cotacoes' },
  { p: '/desempenho/premiacao', r: 'Premiacao' },
  { p: '/desempenho/aceites', r: 'Premiacao' },
  { p: '/concorrencia', r: 'Concorrencia' },
  { p: '/financeiro', r: 'Financeiro' },
  { p: '/contabilidade', r: 'Financeiro' },
  { p: '/crediario', r: 'Financeiro' },
  { p: '/whatsapp', r: 'Whatsapp' },
  { p: '/marketing', r: 'MarketingIa' },
  { p: '/estoque/validade', r: 'Validade' },
  { p: '/estoque/etiquetas', r: 'Etiquetas' },
]

// Rotas que o perfil "Atendente" pode acessar (o resto é bloqueado por URL também).
const ROTAS_ATENDENTE = [
  '/pdv', '/pdv/vendas', '/pdv/sessoes', '/pdv/entregas',
  '/desempenho/meu', '/equipe/escala', '/meu-rh',
  '/cadastros/clientes',
  '/compras/requisicoes',
  '/tutoriais',
  '/estoque/produtos',
  '/estoque/etiquetas', '/estoque/validade', '/estoque/perdas-validade', '/estoque/balanca',
  '/estoque/relatorios',   // hub (atendente só vê a aba Perdas por Validade)
  '/whatsapp',
  '/marketing', '/marketing/clube',
]

// Prefixos que o perfil "Contador" pode acessar (só fiscal e contábil).
const PREFIXOS_CONTADOR = ['/contabilidade', '/contador']

router.beforeEach((to) => {
  const auth = useAuthStore()
  if (!to.meta.publica && !auth.logado) return '/login'
  // Primeiro acesso: antes de qualquer tela, criar a própria senha.
  if (auth.logado && auth.deveTrocarSenha)
    return to.meta.publica || to.path === '/trocar-senha' ? undefined : '/trocar-senha'
  if (to.path === '/trocar-senha') return '/'
  const role = auth.usuario?.role
  // Atendente: se tentar abrir uma tela fora do permitido, manda para o PDV.
  if (auth.logado && role === 'Atendente'
      && !to.meta.publica && !ROTAS_ATENDENTE.includes(to.path)) {
    return '/pdv'
  }
  // Contador: só telas fiscais/contábeis; o resto redireciona para a Contabilidade.
  if (auth.logado && role === 'Contador' && !to.meta.publica
      && !PREFIXOS_CONTADOR.some(p => to.path === p || to.path.startsWith(p + '/'))) {
    return '/contabilidade'
  }

  // Super-admin (dono do produto) é um CONSOLE puro: só o painel de assinaturas,
  // sem o sistema de loja.
  if (auth.logado && auth.superAdmin && !to.meta.publica && to.path !== '/admin') {
    return '/admin'
  }

  // Gate por assinatura/plano (só depois de carregada; antes disso é permissivo,
  // o backend é a trava real). Bloqueada/expirada → tela de regularização.
  if (auth.logado && !auth.superAdmin && !to.meta.publica && to.path !== '/assinatura') {
    const ass = useAssinaturaStore()
    if (ass.carregado) {
      if (ass.bloqueado) return '/assinatura'
      const gate = GATES.find(g => to.path === g.p || to.path.startsWith(g.p + '/'))
      if (gate && !ass.temRecurso(gate.r)) return `/assinatura?recurso=${gate.r}`
    }
  }
})

export default router
