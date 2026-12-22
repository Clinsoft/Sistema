<template>
  <v-app :theme="tema">
    <template v-if="auth.logado && !auth.deveTrocarSenha && !route.path.startsWith('/admissao/') && !route.path.startsWith('/exame/')">
      <!-- Drawer lateral: permanente no desktop, temporário (overlay) no celular -->
      <v-navigation-drawer v-model="drawer" :rail="!mobile && rail"
        :permanent="!mobile" :temporary="mobile">
        <v-list-item nav class="py-3">
          <template #prepend>
            <img :src="branding.faviconUrl || branding.logoUrl" :alt="branding.nome"
              :style="rail ? 'height:34px;width:34px;object-fit:contain' : 'height:40px;width:40px;object-fit:contain'"
              onerror="this.style.display='none';this.nextElementSibling.style.display='inline-flex'"
            />
            <v-icon icon="mdi-sprout" color="success"
              style="display:none" size="28" />
          </template>
          <template #title>
            <span v-if="!rail" class="font-weight-bold text-primary" style="font-size:15px;line-height:1.2">
              {{ branding.nome }}<br>
              <span class="text-caption text-medium-emphasis font-weight-regular">{{ branding.slogan }}</span>
            </span>
          </template>
          <template #append>
            <v-btn :icon="rail ? 'mdi-chevron-right' : 'mdi-chevron-left'"
              variant="text" @click="rail = !rail" />
          </template>
        </v-list-item>

        <v-divider />

        <v-list density="compact" nav open-strategy="multiple">

          <!-- Menu da LOJA (oculto para o super-admin, que é só console de assinaturas) -->
          <template v-if="!auth.superAdmin">
          <!-- 1. Dashboard -->
          <v-list-item v-if="!ehAtendente && !ehContador" prepend-icon="mdi-view-dashboard-outline" title="Dashboard"
            to="/" value="/" color="primary" rounded="lg" />

          <!-- 2. PDV / Vendas -->
          <v-list-group v-if="!ehContador" value="pdv">
            <template #activator="{ props }">
              <v-list-item v-bind="props" prepend-icon="mdi-cash-register"
                title="PDV / Vendas" color="primary" rounded="lg" />
            </template>
            <v-list-item prepend-icon="mdi-point-of-sale" title="Caixa (PDV)"
              to="/pdv" value="/pdv" color="primary" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-history" title="Histórico de Vendas"
              to="/pdv/vendas" value="/pdv/vendas" color="primary" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-cash-lock-open" title="Sessões de Caixa"
              to="/pdv/sessoes" value="/pdv/sessoes" color="primary" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-moped" title="Entregas"
              to="/pdv/entregas" value="/pdv/entregas" color="primary" rounded="lg" class="pl-4" />
            <v-list-item v-if="!ehAtendente" prepend-icon="mdi-keyboard-return" title="Devoluções"
              to="/pdv/devolucoes" value="/pdv/devolucoes" color="warning" rounded="lg" class="pl-4" />
          </v-list-group>

          <!-- 3. Cadastros (inclui Produtos) -->
          <v-list-group v-if="!ehContador" value="cadastros">
            <template #activator="{ props }">
              <v-list-item v-bind="props" prepend-icon="mdi-account-group-outline"
                title="Cadastros" color="primary" rounded="lg" />
            </template>
            <v-list-item v-if="!ehAtendente" prepend-icon="mdi-tag-multiple-outline" title="Categorias"
              to="/cadastros/categorias" value="/cadastros/categorias" color="primary" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-account-group-outline" title="Clientes"
              to="/cadastros/clientes" value="/cadastros/clientes" color="primary" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-history" title="Auditoria (atividade)"
              to="/auditoria" value="/auditoria" color="primary" rounded="lg" class="pl-4" />
            <v-list-item v-if="!ehAtendente" prepend-icon="mdi-truck-delivery-outline" title="Fornecedores"
              to="/cadastros/fornecedores" value="/cadastros/fornecedores" color="primary" rounded="lg" class="pl-4" />
            <v-list-item v-if="!ehAtendente" prepend-icon="mdi-warehouse" title="Locais de Estoque"
              to="/cadastros/locais-estoque" value="/cadastros/locais-estoque" color="primary" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-package-variant-closed" title="Produtos"
              to="/estoque/produtos" value="/estoque/produtos" color="primary" rounded="lg" class="pl-4" />
            <v-list-item v-if="!ehAtendente" prepend-icon="mdi-ruler-square" title="Unidades de Medida"
              to="/cadastros/unidades-medida" value="/cadastros/unidades-medida" color="primary" rounded="lg" class="pl-4" />
          </v-list-group>

          <!-- 4. Financeiro -->
          <v-list-group v-if="!ehAtendente && !ehContador" value="financeiro">
            <template #activator="{ props }">
              <v-list-item v-bind="props" prepend-icon="mdi-currency-usd"
                :append-icon="temRecurso('Financeiro') ? undefined : 'mdi-lock'"
                title="Financeiro" color="primary" rounded="lg" />
            </template>
            <v-list-item prepend-icon="mdi-view-dashboard" title="Painel Financeiro"
              to="/financeiro" value="/financeiro" color="primary" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-cash-plus" title="Contas a Receber"
              to="/financeiro/contas-receber" value="/financeiro/contas-receber" color="success" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-cash-minus" title="Contas a Pagar"
              to="/financeiro/contas-pagar" value="/financeiro/contas-pagar" color="error" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-chart-line" title="DRE"
              to="/financeiro/dre" value="/financeiro/dre" color="primary" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-cash-flow" title="Fluxo de Caixa"
              to="/financeiro/fluxo-caixa" value="/financeiro/fluxo-caixa" color="primary" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-bank-outline" title="Financiamentos"
              to="/financeiro/financiamentos" value="/financeiro/financiamentos" color="brown" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-calendar-check-outline" title="Planejamento & Metas"
              to="/relatorios/planejamento-anual" value="/relatorios/planejamento-anual" color="blue-darken-2" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-credit-card-clock-outline" title="Recebíveis de Cartão"
              to="/financeiro/recebiveis-cartao" value="/financeiro/recebiveis-cartao" color="indigo" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-credit-card-settings-outline" title="Operadoras de Cartão"
              to="/financeiro/operadoras-cartao" value="/financeiro/operadoras-cartao" color="grey-darken-1" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-book-open-outline" title="Contabilidade"
              to="/contabilidade" value="/contabilidade" color="primary" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-account-multiple-outline" title="Crediário"
              to="/crediario" value="/crediario" color="primary" rounded="lg" class="pl-4" />
          </v-list-group>

          <!-- 5. Relatórios -->
          <v-list-group v-if="!ehAtendente && !ehContador" value="relatorios">
            <template #activator="{ props }">
              <v-list-item v-bind="props" prepend-icon="mdi-chart-bar" title="Relatórios" color="primary" rounded="lg" />
            </template>
            <v-list-item prepend-icon="mdi-view-dashboard" title="Painel de Relatórios"
              to="/relatorios" value="/relatorios" color="primary" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-scale-balance" title="Comparativo entre Lojas"
              to="/relatorios/comparativo-lojas" value="/relatorios/comparativo-lojas" color="primary" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-account-clock-outline" title="Clientes Sumidos"
              to="/relatorios/clientes-sumidos" value="/relatorios/clientes-sumidos" color="primary" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-finance" title="Rentabilidade por Categoria"
              to="/relatorios/rentabilidade-categoria" value="/relatorios/rentabilidade-categoria" color="primary" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-calendar-check-outline" title="Resumo do Dia"
              to="/relatorios/resumo-dia" value="/relatorios/resumo-dia" color="primary" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-chart-line-variant" title="Histórico de Faturamento"
              to="/relatorios/historico-faturamento" value="/relatorios/historico-faturamento" color="primary" rounded="lg" class="pl-4" />
          </v-list-group>

          <!-- RH -->
          <v-list-group v-if="!ehContador" value="rh">
            <template #activator="{ props }">
              <v-list-item v-bind="props" prepend-icon="mdi-account-heart-outline" title="RH" color="amber-darken-2" rounded="lg" />
            </template>
            <v-list-item v-if="ehGestor" prepend-icon="mdi-account-alert-outline" title="Pendências do RH"
              to="/equipe/pendencias" value="/equipe/pendencias" color="amber-darken-2" rounded="lg" class="pl-4" />
            <v-list-item v-if="!ehAtendente" prepend-icon="mdi-account-tie-outline" title="Colaboradores"
              to="/cadastros/colaboradores" value="/cadastros/colaboradores" color="amber-darken-2" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-account-plus-outline" title="Admissão"
              to="/equipe/admissao" value="/equipe/admissao" color="amber-darken-2" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-calendar-account-outline" title="Escala de Trabalho"
              to="/equipe/escala" value="/equipe/escala" color="amber-darken-2" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-clock-check-outline" title="Ponto"
              to="/equipe/ponto" value="/equipe/ponto" color="amber-darken-2" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-monitor-account" title="Terminal de Ponto"
              to="/ponto" value="/ponto" color="amber-darken-2" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-email-newsletter" title="Holerites, Comunicados e Férias"
              to="/equipe/comunicacao" value="/equipe/comunicacao" color="amber-darken-2" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-calendar-star" title="Feriados"
              to="/equipe/feriados" value="/equipe/feriados" color="amber-darken-2" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-medical-bag" title="Faltas e Atestados"
              to="/equipe/faltas" value="/equipe/faltas" color="amber-darken-2" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-folder-account-outline" title="Pasta da Colaboradora"
              to="/equipe/pasta" value="/equipe/pasta" color="amber-darken-2" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-clipboard-text-outline" title="Avaliações e Pesquisas"
              to="/equipe/avaliacoes" value="/equipe/avaliacoes" color="amber-darken-2" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-file-certificate-outline" title="Documentos da Empresa"
              to="/equipe/documentos" value="/equipe/documentos" color="amber-darken-2" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-alert-octagon-outline" title="Advertências"
              to="/equipe/advertencias" value="/equipe/advertencias" color="amber-darken-2" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-exit-run" title="Desligamentos"
              to="/equipe/desligamentos" value="/equipe/desligamentos" color="amber-darken-2" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-hospital-box-outline" title="Acidentes de Trabalho (CAT)"
              to="/equipe/acidentes" value="/equipe/acidentes" color="amber-darken-2" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-gift-outline" title="13º salário"
              to="/equipe/13-salario" value="/equipe/13-salario" color="amber-darken-2" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-chart-line" title="Indicadores de RH"
              to="/equipe/indicadores" value="/equipe/indicadores" color="amber-darken-2" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-account-cash-outline" title="Prever folha"
              color="amber-darken-2" rounded="lg" class="pl-4" :disabled="gerandoFolha" @click="preverFolha">
              <template #append><v-progress-circular v-if="gerandoFolha" indeterminate size="16" width="2" /></template>
            </v-list-item>
            <v-list-item v-if="ehGestor" prepend-icon="mdi-trophy-outline" title="Premiação por Desempenho"
              :append-icon="temRecurso('Premiacao') ? undefined : 'mdi-lock'"
              to="/desempenho/premiacao" value="/desempenho/premiacao" color="amber-darken-2" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-file-sign" title="Aceites da Premiação"
              :append-icon="temRecurso('Premiacao') ? undefined : 'mdi-lock'"
              to="/desempenho/aceites" value="/desempenho/aceites" color="amber-darken-2" rounded="lg" class="pl-4" />
            <v-list-item v-if="!ehContador" prepend-icon="mdi-account-box-outline" title="Meu RH"
              to="/meu-rh" value="/meu-rh" color="amber-darken-2" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-medal-outline" title="Meu Desempenho"
              to="/desempenho/meu" value="/desempenho/meu" color="amber-darken-2" rounded="lg" class="pl-4" />
          </v-list-group>

          <!-- Contabilidade avulsa só para o Contador (o grupo Financeiro fica oculto para ele) -->
          <v-list-item v-if="ehContador" prepend-icon="mdi-book-open-outline" title="Contabilidade"
            to="/contabilidade" value="/contabilidade" color="primary" rounded="lg" />

          <v-list-group v-if="!ehAtendente && !ehContador" value="compras">
            <template #activator="{ props }">
              <v-list-item v-bind="props" prepend-icon="mdi-truck-delivery-outline"
                title="Compras" color="primary" rounded="lg" />
            </template>
            <v-list-item prepend-icon="mdi-clipboard-list-outline" title="Pedido de Compra"
              to="/compras" value="/compras" color="primary" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-clipboard-text-outline" title="Requisições de Compra"
              to="/compras/requisicoes" value="/compras/requisicoes" color="primary" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-file-compare" title="Comparar Cotações"
              :append-icon="temRecurso('Cotacoes') ? undefined : 'mdi-lock'"
              to="/compras/cotacoes" value="/compras/cotacoes" color="primary" rounded="lg" class="pl-4" />
            <v-list-item v-if="ehGestor" prepend-icon="mdi-cart-arrow-down" title="Sugestão de Compra"
              to="/estoque/sugestao-compra" value="/estoque/sugestao-compra" color="primary" rounded="lg" class="pl-4" />
          </v-list-group>

          <!-- Atendente: só a requisição de compra (pedir o que falta) -->
          <v-list-item v-if="ehAtendente" prepend-icon="mdi-clipboard-text-outline" title="Requisição de Compra"
            to="/compras/requisicoes" value="/compras/requisicoes" color="primary" rounded="lg" />

          <!-- Estoque (sem Produtos) -->
          <v-list-group v-if="!ehContador" value="estoque">
            <template #activator="{ props }">
              <v-list-item v-bind="props" prepend-icon="mdi-package-variant-closed"
                title="Estoque" color="primary" rounded="lg" />
            </template>
            <v-list-item v-if="!ehAtendente" prepend-icon="mdi-view-dashboard" title="Painel Estoque"
              to="/estoque" value="/estoque" color="primary" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-clipboard-list-outline" title="Relatórios"
              to="/estoque/relatorios" value="/estoque/relatorios" color="primary" rounded="lg" class="pl-4" />
            <v-list-item v-if="!ehAtendente" prepend-icon="mdi-transfer" title="Transferências"
              to="/estoque/transferencias" value="/estoque/transferencias" color="primary" rounded="lg" class="pl-4" />
            <v-list-item v-if="!ehAtendente" prepend-icon="mdi-tune-vertical" title="Ajuste de Estoque"
              to="/estoque/ajuste" value="/estoque/ajuste" color="primary" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-tag-outline" title="Etiquetas"
              to="/estoque/etiquetas" value="/estoque/etiquetas" color="primary" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-calendar-alert" title="Controle de Validade"
              to="/estoque/validade" value="/estoque/validade" color="error" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-scale" title="Exportar para Balança"
              to="/estoque/balanca" value="/estoque/balanca" color="teal" rounded="lg" class="pl-4" />
            <v-list-item v-if="!ehAtendente" prepend-icon="mdi-package-variant-closed" title="Materiais de Consumo"
              to="/estoque/materiais" value="/estoque/materiais" color="teal" rounded="lg" class="pl-4" />
            <v-list-item v-if="!ehAtendente" prepend-icon="mdi-desktop-classic" title="Ativo Imobilizado"
              to="/estoque/ativos" value="/estoque/ativos" color="indigo" rounded="lg" class="pl-4" />
            <v-list-item v-if="!ehAtendente" prepend-icon="mdi-currency-usd" title="Alterar Preços"
              to="/estoque/alterar-precos" value="/estoque/alterar-precos" color="primary" rounded="lg" class="pl-4" />
            <v-list-item v-if="!ehAtendente" prepend-icon="mdi-map-marker-radius" title="Concorrência"
              :append-icon="temRecurso('Concorrencia') ? undefined : 'mdi-lock'"
              to="/concorrencia" value="/concorrencia" color="deep-purple" rounded="lg" class="pl-4" />
          </v-list-group>

          <v-list-group v-if="!ehAtendente && !ehContador" value="fiscal">
            <template #activator="{ props }">
              <v-list-item v-bind="props" prepend-icon="mdi-file-document-outline" title="Fiscal" color="primary" rounded="lg" />
            </template>
            <v-list-item prepend-icon="mdi-file-document-outline" title="Fiscal / NF-e"
              to="/fiscal" value="/fiscal" color="primary" rounded="lg" class="pl-4" />
            <v-list-item prepend-icon="mdi-truck-outline" title="CT-e recebidos"
              to="/fiscal/cte-recebidos" value="/fiscal/cte-recebidos" color="primary" rounded="lg" class="pl-4" />
          </v-list-group>

          <v-list-item v-if="!ehContador" prepend-icon="mdi-bullhorn-outline" title="Marketing"
            :append-icon="temRecurso('MarketingIa') ? undefined : 'mdi-lock'"
            to="/marketing" value="/marketing" color="primary" rounded="lg" />

          <v-list-item v-if="!ehContador" prepend-icon="mdi-whatsapp" title="WhatsApp"
            :append-icon="temRecurso('Whatsapp') ? undefined : 'mdi-lock'"
            to="/whatsapp" value="/whatsapp" color="primary" rounded="lg" />
          </template>

          <!-- Painel SaaS (só o dono do produto / super-admin) -->
          <v-list-item v-if="auth.superAdmin" prepend-icon="mdi-shield-crown-outline" title="Administração (SaaS)"
            to="/admin" value="/admin" color="deep-purple-darken-1" rounded="lg" />

        </v-list>

        <template #append>
          <v-divider />
          <v-list density="compact" nav class="pb-2">
            <v-list-item v-if="!ehContador" prepend-icon="mdi-school-outline" title="Tutoriais"
              to="/tutoriais" value="/tutoriais" color="primary" rounded="lg" />
            <v-list-item v-if="!ehAtendente && !ehContador" prepend-icon="mdi-cog-outline" title="Configurações"
              to="/configuracoes" color="primary" rounded="lg" />
            <v-list-item v-if="!ehAtendente && !ehContador" prepend-icon="mdi-store-outline" title="Filiais / Unidades"
              to="/configuracoes/filiais" color="primary" rounded="lg" />
            <v-list-item v-if="ehAdmin" prepend-icon="mdi-heart-pulse" title="Saúde dos Jobs"
              to="/configuracoes/saude-jobs" color="primary" rounded="lg" />
            <v-list-item v-if="atestadosPend.length" prepend-icon="mdi-medical-bag" title="Enviar atestado"
              base-color="amber-darken-3" rounded="lg" @click="atestadoDlg?.reabrir()" />
            <v-list-item prepend-icon="mdi-logout" title="Sair"
              @click="auth.sair()" color="error" rounded="lg" />
          </v-list>
        </template>
      </v-navigation-drawer>

      <!-- Top bar (escondida no PDV mobile, que tem barra própria em tela cheia) -->
      <v-app-bar v-if="!pdvFullscreen" elevation="1" color="surface">
        <template #prepend>
          <v-btn :icon="mobile ? 'mdi-menu' : (rail ? 'mdi-menu' : 'mdi-menu-open')"
            variant="text" @click="mobile ? (drawer = !drawer) : (rail = !rail)" />
        </template>
        <v-app-bar-title>
          <span class="text-body-1 font-weight-medium">{{ tituloPagina }}</span>
        </v-app-bar-title>
        <template #append>
          <!-- Seletor de filial (aparece quando há mais de uma unidade) -->
          <v-menu v-if="auth.temFiliais" offset-y>
            <template #activator="{ props }">
              <v-btn v-bind="props" variant="tonal" color="primary" class="mr-2"
                prepend-icon="mdi-store-outline" append-icon="mdi-chevron-down"
                size="small" style="max-width:240px">
                <span class="text-truncate" style="max-width:160px">
                  {{ auth.empresaAtual?.nomeFantasia ?? 'Selecionar unidade' }}
                </span>
                <v-chip v-if="auth.empresaAtual?.tipoUnidade === 'Filial'"
                  size="x-small" color="warning" variant="tonal" class="ml-1">Filial</v-chip>
              </v-btn>
            </template>
            <v-list min-width="260" density="compact">
              <v-list-subheader>Selecionar unidade</v-list-subheader>
              <v-list-item v-for="f in auth.filiais" :key="f.id"
                :active="f.id === auth.empresaId"
                active-color="primary"
                @click="auth.trocarFilial(f.id)">
                <template #prepend>
                  <v-icon :icon="f.tipoUnidade === 'Matriz' ? 'mdi-home-city-outline' : 'mdi-store-outline'"
                    size="18" class="mr-2" />
                </template>
                <v-list-item-title>{{ f.nomeFantasia }}</v-list-item-title>
                <v-list-item-subtitle class="text-caption">
                  {{ f.tipoUnidade }} · {{ f.cnpj }}
                </v-list-item-subtitle>
                <template #append>
                  <v-icon v-if="f.id === auth.empresaId" icon="mdi-check" color="primary" size="16" />
                </template>
              </v-list-item>
              <v-divider />
              <v-list-item prepend-icon="mdi-plus" title="Cadastrar nova filial"
                to="/configuracoes/filiais" density="compact" color="primary" />
            </v-list>
          </v-menu>

          <!-- Atendente: loja FIXA (loja de origem), sem poder trocar -->
          <v-btn v-if="ehAtendente && auth.lojaAtual" variant="tonal" color="deep-orange" class="mr-2"
            prepend-icon="mdi-storefront-outline" size="small" style="max-width:220px"
            :ripple="false" title="Sua loja de origem">
            <span class="text-truncate" style="max-width:150px">{{ auth.lojaAtual?.nome }}</span>
            <v-icon icon="mdi-lock" size="14" class="ml-1" />
          </v-btn>

          <!-- Seletor de LOJA/unidade (separa a operação: estoque, etiquetas, vendas) -->
          <v-menu v-else-if="auth.lojas.length > 1" offset-y>
            <template #activator="{ props }">
              <v-btn v-bind="props" variant="tonal" color="deep-orange" class="mr-2"
                prepend-icon="mdi-storefront-outline" append-icon="mdi-chevron-down"
                size="small" style="max-width:220px">
                <span class="text-truncate" style="max-width:150px">
                  {{ auth.lojaAtual?.nome ?? 'Todas as lojas' }}
                </span>
              </v-btn>
            </template>
            <v-list min-width="240" density="compact">
              <v-list-subheader>Loja / unidade</v-list-subheader>
              <v-list-item :active="!auth.lojaAtualId" active-color="deep-orange"
                @click="auth.setLoja(null)">
                <template #prepend><v-icon icon="mdi-earth" size="18" class="mr-2" /></template>
                <v-list-item-title>Todas as lojas</v-list-item-title>
              </v-list-item>
              <v-list-item v-for="l in auth.lojas" :key="l.id"
                :active="l.id === auth.lojaAtualId" active-color="deep-orange"
                @click="auth.setLoja(l.id)">
                <template #prepend><v-icon icon="mdi-storefront-outline" size="18" class="mr-2" /></template>
                <v-list-item-title>{{ l.nome }}</v-list-item-title>
                <template #append>
                  <v-icon v-if="l.id === auth.lojaAtualId" icon="mdi-check" color="deep-orange" size="16" />
                </template>
              </v-list-item>
            </v-list>
          </v-menu>

          <v-btn :icon="tema === 'clinsoftLight' ? 'mdi-weather-night' : 'mdi-weather-sunny'"
            variant="text" @click="alternarTema" />
          <v-menu offset-y :close-on-content-click="false" @update:model-value="v => v && carregarNotificacoes()">
            <template #activator="{ props }">
              <v-btn v-bind="props" variant="text" icon>
                <v-badge :content="totalNotif" :model-value="totalNotif > 0" color="error" max="99">
                  <v-icon>{{ totalNotif > 0 ? 'mdi-bell-ring-outline' : 'mdi-bell-outline' }}</v-icon>
                </v-badge>
              </v-btn>
            </template>
            <v-list min-width="320" max-width="380" density="compact">
              <v-list-subheader>Notificações</v-list-subheader>
              <v-list-item v-if="!notifLista.length" class="text-medium-emphasis">
                <v-list-item-title class="text-body-2">Tudo em dia 🎉</v-list-item-title>
                <v-list-item-subtitle class="text-caption">Nenhum alerta no momento.</v-list-item-subtitle>
              </v-list-item>
              <v-list-item v-for="n in notifLista" :key="n.tipo" @click="abrirNotificacao(n)">
                <template #prepend>
                  <v-icon :icon="n.icone" :color="n.cor" class="mr-2" />
                </template>
                <v-list-item-title class="text-body-2 font-weight-medium">
                  {{ n.titulo }}
                  <v-chip size="x-small" :color="n.cor" variant="tonal" class="ml-1">{{ n.quantidade }}</v-chip>
                </v-list-item-title>
                <v-list-item-subtitle class="text-caption">{{ n.texto }}</v-list-item-subtitle>
                <div v-if="n.porLoja && n.porLoja.length" class="mt-1 d-flex flex-wrap">
                  <v-chip v-for="l in n.porLoja" :key="l.loja" size="x-small" variant="tonal"
                    :color="n.cor" class="mr-1 mb-1">
                    <v-icon start size="12">mdi-store</v-icon>{{ l.loja }}: <b class="ml-1">{{ l.quantidade }}</b>
                  </v-chip>
                </div>
              </v-list-item>
              <v-divider v-if="notifLista.length" />
              <v-list-item v-if="notifLista.length" class="text-caption text-center text-medium-emphasis"
                @click="carregarNotificacoes()">
                <v-list-item-title class="text-caption">Atualizar</v-list-item-title>
              </v-list-item>
            </v-list>
          </v-menu>
          <v-avatar color="primary" size="36" class="mr-2" style="cursor:pointer">
            <span class="text-caption text-white">{{ auth.iniciais }}</span>
          </v-avatar>
        </template>
      </v-app-bar>

      <v-main>
        <!-- Faixa de teste grátis: mostra o botão de pagamento desde o cadastro. -->
        <v-alert v-if="assinatura.emTrial && !auth.superAdmin" type="info" variant="tonal"
          density="comfortable" class="mb-0 rounded-0" icon="mdi-gift-outline">
          <div class="d-flex align-center flex-wrap" style="gap:8px">
            <span>Você está no <strong>teste grátis</strong> — faltam <strong>{{ assinatura.diasTrial }}</strong> dia(s). Assine para não perder o acesso.</span>
            <v-spacer />
            <v-btn size="small" color="success" variant="flat" prepend-icon="mdi-credit-card-outline" to="/assinatura">Assinar agora</v-btn>
          </div>
        </v-alert>
        <v-alert v-if="balancaPendentes > 0" type="warning" variant="tonal"
          density="comfortable" class="mb-0 rounded-0" icon="mdi-scale-balance">
          <div class="d-flex align-center flex-wrap" style="gap:8px">
            <span>
              <strong>{{ balancaPendentes }}</strong>
              {{ balancaPendentes === 1 ? 'produto por kg está' : 'produtos por kg estão' }}
              aguardando envio à balança (troca de valor ou item novo).
            </span>
            <v-spacer />
            <v-btn size="small" color="warning" variant="flat"
              prepend-icon="mdi-scale" to="/estoque/balanca">Exportar agora</v-btn>
          </div>
        </v-alert>
        <v-container fluid :class="mobile ? 'pa-0' : 'pa-4'">
          <router-view v-slot="{ Component }">
            <transition name="fade" mode="out-in">
              <component :is="Component" />
            </transition>
          </router-view>
        </v-container>
        <AceiteEscalaDialog v-if="!ehContador" />
        <AtestadoPendenteDialog v-if="!ehContador" ref="atestadoDlg" />
        <ClimaPendenteDialog v-if="!ehContador" />
        <ComunicadoPendenteDialog v-if="!ehContador" />
        <LembreteAbastecimento v-if="!ehContador" />
      </v-main>
    </template>

    <!-- Login -->
    <!-- Ao sair, a tela interna não pode ser remontada sem usuário (dava "Erro ao carregar" na hora de sair) -->
    <router-view v-else-if="auth.logado || route.meta.publica" />

    <!-- Snackbar global -->
    <v-snackbar v-model="notif.visivel" :color="notif.cor"
      :timeout="notif.cor === 'error' ? -1 : 3500"
      location="bottom right" multi-line>
      <span style="white-space:pre-wrap">{{ notif.mensagem }}</span>
      <template #actions>
        <v-btn variant="text" @click="notif.fechar()">Fechar</v-btn>
      </template>
    </v-snackbar>
  </v-app>
</template>

<script setup lang="ts">
import { ref, computed, watch, onMounted } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import api from '@/composables/useApi'
import { useDisplay } from 'vuetify'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'
import { useUiStore } from '@/stores/ui'
import { useAssinaturaStore } from '@/stores/assinatura'
import { storeToRefs } from 'pinia'
import { branding } from '@/branding'
import AceiteEscalaDialog from '@/modules/equipe/AceiteEscalaDialog.vue'
import AtestadoPendenteDialog from '@/modules/equipe/AtestadoPendenteDialog.vue'
import ComunicadoPendenteDialog from '@/modules/equipe/ComunicadoPendenteDialog.vue'
import ClimaPendenteDialog from '@/modules/equipe/ClimaPendenteDialog.vue'
import LembreteAbastecimento from '@/modules/equipe/LembreteAbastecimento.vue'

const auth = useAuthStore()
const notif = useNotifStore()
const route = useRoute()
const router = useRouter()
const gerandoFolha = ref(false)
async function preverFolha() {
  if (!confirm('Gerar a previsão da folha do mês em Contas a Pagar (salários, FGTS, INSS)? Se já foi gerada, nada é duplicado.')) return
  gerandoFolha.value = true
  try {
    const r = await api.post('/folha/gerar-previsao')
    const qtd = r.data?.contasGeradas ?? 0
    if (qtd > 0) notif.ok(`Previsão de folha gerada: ${qtd} conta(s) para ${r.data.competencia}.`)
    else notif.aviso('A folha desta competência já havia sido gerada (nada duplicado).')
    router.push('/financeiro/contas-pagar')
  } catch { notif.erro('Erro ao gerar previsão de folha.') }
  finally { gerandoFolha.value = false }
}
const { mobile } = useDisplay()
const ui = useUiStore()
const { drawer } = storeToRefs(ui)
const assinatura = useAssinaturaStore()
// Atalho para o template: libera item do menu conforme o plano da assinatura.
const temRecurso = (nome: string) => assinatura.temRecurso(nome)

// No celular o menu começa fechado (overlay); no desktop começa aberto.
drawer.value = !mobile.value
const rail = ref(false)
const tema = ref<'ecoGranelLight' | 'ecoGranelDark'>('ecoGranelLight')

const tituloPagina = computed(() => (route.meta.titulo as string) ?? branding.nome)

// Perfil "Atendente" só enxerga um conjunto reduzido de telas no menu.
const ehAtendente = computed(() => auth.usuario?.role === 'Atendente')
const ehContador = computed(() => auth.usuario?.role === 'Contador')
const ehGestor = computed(() => auth.usuario?.role === 'Administrador' || auth.usuario?.role === 'Gerente')
const ehAdmin = computed(() => auth.usuario?.role === 'Administrador')

// ── Sininho de notificações ──────────────────────────────────────
const notificacoes = ref<any[]>([])
const atestadoDlg = ref<any>(null)
const atestadosPend = computed<any[]>(() => atestadoDlg.value?.pendentes ?? [])
const fmtDM = (s: string) => s.split('-').reverse().slice(0, 2).join('/')
// Atestado pendente da própria colaboradora entra no topo do sininho
const notifLista = computed<any[]>(() => {
  const a = atestadosPend.value
  if (!a.length) return notificacoes.value
  return [{ tipo: 'atestado', titulo: 'Enviar atestado', quantidade: a.length, icone: 'mdi-medical-bag', cor: 'amber-darken-3',
    texto: a.map(p => `Dia ${fmtDM(p.data)} — prazo ${new Date(p.prazo).toLocaleString('pt-BR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' })}`).join(' · ') },
    ...notificacoes.value]
})
const totalNotif = computed(() => notifLista.value.reduce((s, n) => s + (n.quantidade ?? 0), 0))
async function carregarNotificacoes() {
  if (!auth.logado || !auth.empresaId) return
  try {
    const { data } = await api.get('/notificacoes', { params: { empresaId: auth.empresaId } })
    notificacoes.value = data.itens ?? []
  } catch { notificacoes.value = [] }
}
function abrirNotificacao(n: any) { if (n?.tipo === 'atestado') { atestadoDlg.value?.reabrir(); return } if (n?.rota) router.push(n.rota) }

// Pendência de balança: produtos de peso com troca de preço ou recém-criados
// precisam ter o arquivo reexportado para a balança. Só avisa (não trava).
const balancaPendentes = ref(0)
async function carregarPendenciasBalanca() {
  if (!auth.logado || !auth.empresaId) return
  try {
    // Respeita a loja selecionada: pendência da balança é por loja (só produtos
    // com movimentação naquele local). Sem loja selecionada = empresa toda.
    const { data } = await api.get('/balanca/pendencias', {
      params: { empresaId: auth.empresaId, localEstoqueId: auth.lojaAtualId },
    })
    balancaPendentes.value = data?.pendentes ?? 0
  } catch { balancaPendentes.value = 0 }
}
// Ao trocar a loja no seletor do topo, recalcula a pendência da balança.
watch(() => auth.lojaAtualId, carregarPendenciasBalanca)

onMounted(() => {
  carregarNotificacoes()
  // Atualiza ao voltar o foco pra aba (a atendente fica o dia todo na mesma tela).
  document.addEventListener('visibilitychange', () => { if (!document.hidden) carregarNotificacoes() })
  carregarPendenciasBalanca()
  setInterval(carregarNotificacoes, 5 * 60 * 1000)  // atualiza a cada 5 min
  setInterval(carregarPendenciasBalanca, 5 * 60 * 1000)
  // Mantém a lista de lojas sempre fresca (reflete lojas ativadas/inativadas
  // sem precisar relogar). Sessões antigas também passam a ter o seletor.
  if (auth.logado) auth.carregarLojas()
  if (auth.logado) assinatura.carregar()   // hidrata plano/recursos ao recarregar a página
  if (auth.logado) auth.verificarSuperAdmin().then(() => {
    // Super-admin abre direto no painel (console puro, sem o sistema de loja).
    if (auth.superAdmin && route.path !== '/admin') router.push('/admin')
  })
  auth.fixarLojaAtendente()   // atendente sempre preso à própria loja (corrige localStorage antigo)
})
watch(() => route.path, () => { if (route.path === '/estoque/produtos' || route.path === '/financeiro/contas-pagar') carregarNotificacoes() })
// Reavalia a pendência ao entrar/sair da balança, produtos e alteração de preços.
watch(() => route.path, (p) => {
  if (['/estoque/balanca', '/estoque/produtos', '/estoque/alterar-precos', '/pdv'].includes(p)) carregarPendenciasBalanca()
})
// No celular, o PDV ocupa a tela inteira (esconde a app-bar branca redundante).
const pdvFullscreen = computed(() => mobile.value && route.path === '/pdv')

// Ao navegar no celular, fecha o menu overlay; ao alternar mobile/desktop, ajusta.
watch(() => route.path, () => { if (mobile.value) drawer.value = false })
watch(mobile, m => { drawer.value = !m })

function alternarTema() {
  tema.value = tema.value === 'ecoGranelLight' ? 'ecoGranelDark' : 'ecoGranelLight'
}
</script>

<style>
.fade-enter-active, .fade-leave-active { transition: opacity .15s ease; }
.fade-enter-from, .fade-leave-to { opacity: 0; }
</style>
