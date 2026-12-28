<template>
  <div>
    <v-row class="mb-2">
      <v-col>
        <div class="text-h6 font-weight-bold">{{ saudacao }}, {{ auth.usuario?.nome?.split(' ')?.[0] }}!</div>
        <div class="text-body-2 text-medium-emphasis">{{ dataHoje }}</div>
      </v-col>
    </v-row>

    <!-- Cards de resumo -->
    <v-row>
      <v-col v-for="card in cards" :key="card.titulo" cols="12" sm="6" md="3">
        <v-card rounded="xl" elevation="1" :to="card.to">
          <v-card-text class="d-flex align-center pa-4">
            <v-avatar :color="card.cor" size="52" class="mr-4">
              <v-icon :icon="card.icon" color="white" size="28" />
            </v-avatar>
            <div>
              <div class="text-h5 font-weight-bold">{{ card.valor }}</div>
              <div class="text-caption text-medium-emphasis">{{ card.titulo }}</div>
            </div>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>

    <!-- Markup · Lucro bruto · Lucro líquido (mesma base do DRE: mês e loja escolhidos) -->
    <v-row class="mt-1">
      <v-col v-for="card in cardsLucro" :key="card.titulo" cols="12" sm="4">
        <v-card rounded="xl" elevation="1" to="/financeiro/dre" height="100%">
          <v-card-text class="d-flex align-center pa-4">
            <v-avatar :color="card.cor" size="52" class="mr-4">
              <v-icon :icon="card.icon" color="white" size="28" />
            </v-avatar>
            <div>
              <div class="text-caption text-medium-emphasis">
                {{ card.titulo }} — {{ calMesLabel }}{{ lojaAtualNome ? ` · ${lojaAtualNome}` : '' }}
              </div>
              <div class="text-h5 font-weight-bold" :class="card.classe">{{ card.valor }}</div>
              <div class="text-caption text-medium-emphasis">{{ card.detalhe }}</div>
            </div>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>

    <!-- FAIXA: Resultado do mês (Ponto de Equilíbrio · DRE) -->
    <v-row class="mt-1">
      <v-col cols="12" md="6">
        <v-card rounded="xl" elevation="1" height="100%">
          <v-card-title class="pa-4 pb-2 text-body-1 font-weight-bold d-flex align-center">
            <v-icon icon="mdi-chart-donut" class="mr-2" color="deep-purple" />
            Ponto de Equilíbrio — {{ calMesLabel }}
            <v-chip v-if="lojaAtualNome" size="x-small" color="deep-purple" variant="tonal" label class="ml-2">
              {{ lojaAtualNome }}
            </v-chip>
            <v-btn icon size="x-small" variant="text" color="deep-purple"
              @click="analisarCard('Ponto de Equilíbrio', dadosPe)">
              <v-icon>mdi-lightbulb-on-outline</v-icon>
              <v-tooltip activator="parent" location="top">Análise inteligente</v-tooltip>
            </v-btn>
            <v-btn icon="mdi-chevron-left" size="x-small" variant="text" density="comfortable" class="ml-1" @click="mudarMes(-1)" />
            <v-btn icon="mdi-chevron-right" size="x-small" variant="text" density="comfortable" @click="mudarMes(1)" />
            <v-spacer />
            <v-chip v-if="peView" :color="peView.peAtingido ? 'success' : 'warning'" size="small" label>
              {{ peView.peAtingido ? 'Atingido ✓' : peView.percentualAtingido + '% do PE' }}
            </v-chip>
          </v-card-title>

          <v-card-text v-if="carregandoPe" class="d-flex justify-center pa-8">
            <v-progress-circular indeterminate color="deep-purple" />
          </v-card-text>

          <v-card-text v-else-if="!peView || peView.pontoEquilibrio === 0" class="text-center text-medium-emphasis pa-6">
            <v-icon icon="mdi-information-outline" class="mb-2" size="32" />
            <div v-if="!peView || peView.totalCustosFixos === 0" class="text-body-2">
              Cadastre <strong>contas a pagar</strong> do mês para calcular o ponto de equilíbrio.
            </div>
            <div v-else class="text-body-2">
              Sem <strong>vendas</strong> para calcular a margem de contribuição. Registre vendas
              (ou tenha histórico dos últimos 90 dias) para projetar o ponto de equilíbrio.
            </div>
            <v-btn class="mt-3" size="small" variant="tonal" color="deep-purple"
              :to="!peView || peView.totalCustosFixos === 0 ? '/financeiro/contas-pagar' : '/pdv'">
              {{ !peView || peView.totalCustosFixos === 0 ? 'Ver contas a pagar' : 'Ir para o PDV' }}
            </v-btn>
          </v-card-text>

          <v-card-text v-else class="pb-2">
            <div class="d-flex justify-space-between text-caption text-medium-emphasis mb-1">
              <span>Faturamento acumulado</span>
              <span class="font-weight-bold">{{ fmt(peView.faturamentoMes) }} / {{ fmt(peView.pontoEquilibrio) }}</span>
            </div>
            <v-progress-linear
              :model-value="Math.min(peView.percentualAtingido, 100)"
              :color="peView.peAtingido ? 'success' : peView.percentualAtingido >= 75 ? 'warning' : 'deep-purple'"
              height="22" rounded class="mb-4"
            >
              <template #default>
                <span class="text-caption font-weight-bold" style="color:white">{{ peView.percentualAtingido }}%</span>
              </template>
            </v-progress-linear>

            <!-- Indicadores em grade 2x2 -->
            <v-row dense class="mb-3">
              <v-col cols="6">
                <div class="pe-stat">
                  <div class="pe-stat-lbl">{{ lojaAtualNome ? 'Custos fixos (loja)' : 'Custos fixos (mês)' }}</div>
                  <div class="pe-stat-val text-error">{{ fmt(peView.totalCustosFixos) }}</div>
                </div>
              </v-col>
              <v-col cols="6">
                <div class="pe-stat">
                  <div class="pe-stat-lbl">
                    Margem de contribuição
                    <span v-if="peView.margemEstimada" class="text-warning" title="Estimada pelos últimos 90 dias (mês sem vendas)">*</span>
                  </div>
                  <div class="pe-stat-val text-deep-purple">{{ peView.percentualMargemContribuicao }}%</div>
                  <div v-if="peView.margemEstimada" class="text-caption text-warning" style="font-size:.6rem;line-height:1">
                    estimada (90 dias)
                  </div>
                </div>
              </v-col>
              <v-col cols="6">
                <div class="pe-stat">
                  <div class="pe-stat-lbl">PE calculado</div>
                  <div class="pe-stat-val">{{ fmt(peView.pontoEquilibrio) }}</div>
                </div>
              </v-col>
              <v-col cols="6">
                <div class="pe-stat" :class="peView.peAtingido ? 'pe-stat--ok' : 'pe-stat--warn'">
                  <div class="pe-stat-lbl">{{ peView.peAtingido ? 'Lucro acima do PE' : 'Falta atingir' }}</div>
                  <div class="pe-stat-val" :class="peView.peAtingido ? 'text-success' : 'text-warning'">
                    {{ peView.peAtingido ? '+' + fmt(peView.lucroAcimaPE) : fmt(peView.pontoEquilibrio - peView.faturamentoMes) }}
                  </div>
                </div>
              </v-col>
            </v-row>

            <!-- PE operacional (sem o financiamento/dívida) -->
            <div v-if="peView.pontoEquilibrioOperacional != null && (peView.financiamentoMes ?? 0) > 0"
              class="d-flex justify-space-between align-center px-2 py-1 mb-2 rounded"
              style="background:rgba(103,58,183,.06);font-size:.7rem">
              <span class="text-medium-emphasis">
                <v-icon size="13" color="deep-purple">mdi-store-cog-outline</v-icon>
                PE operacional <span class="text-medium-emphasis" title="Sem a dívida/investimento do mês (financiamento + imobilizado financiado)">(sem dívida)</span>
              </span>
              <span class="font-weight-bold text-deep-purple">{{ fmt(peView.pontoEquilibrioOperacional) }}</span>
              <span class="text-medium-emphasis" title="Financiamento + imobilizado financiado">dívida {{ fmt(peView.financiamentoMes || 0) }}</span>
            </div>

            <canvas ref="peCanvas" height="90" style="width:100%" />

            <!-- Ponto de equilíbrio por loja -->
            <template v-if="peLojas && peLojas.lojas.length > 1">
              <v-btn variant="text" size="small" color="deep-purple" class="mt-1"
                @click="mostrarPeLojas = !mostrarPeLojas">
                <v-icon start>{{ mostrarPeLojas ? 'mdi-chevron-up' : 'mdi-store-outline' }}</v-icon>
                {{ mostrarPeLojas ? 'Ocultar por loja' : 'Ver por loja' }}
              </v-btn>
              <v-expand-transition>
                <div v-show="mostrarPeLojas" class="mt-1">
                  <div v-for="l in peLojas.lojas" :key="l.lojaId" class="pe-loja">
                    <div class="d-flex justify-space-between align-center mb-1">
                      <span class="text-caption font-weight-bold">{{ l.loja }}</span>
                      <v-chip :color="l.peAtingido ? 'success' : 'warning'" size="x-small" label>
                        {{ l.peAtingido ? 'Atingido ✓' : l.percentualAtingido + '%' }}
                      </v-chip>
                    </div>
                    <v-progress-linear :model-value="Math.min(l.percentualAtingido, 100)"
                      :color="l.peAtingido ? 'success' : l.percentualAtingido >= 75 ? 'warning' : 'deep-purple'"
                      height="16" rounded class="mb-1">
                      <span class="text-caption" style="color:white;font-size:.6rem">{{ fmt(l.faturamentoMes) }} / {{ fmt(l.pontoEquilibrio) }}</span>
                    </v-progress-linear>
                    <div class="d-flex justify-space-between text-caption text-medium-emphasis mb-2" style="font-size:.65rem">
                      <span>
                        Custos fixos {{ fmt(l.custosFixos) }}
                        <span v-if="l.funcionarios">· {{ l.funcionarios }} func.</span>
                      </span>
                      <span>
                        MC {{ l.percentualMargemContribuicao }}%<span v-if="l.margemEstimada" class="text-warning" title="Estimada (90 dias)">*</span>
                      </span>
                      <span :class="l.peAtingido ? 'text-success' : 'text-warning'">
                        {{ l.peAtingido ? '+' + fmt(l.lucroAcimaPE) : 'falta ' + fmt(l.faltaAtingir) }}
                      </span>
                    </div>
                  </div>
                  <div v-if="peLojas.custoCompartilhado > 0" class="text-caption text-medium-emphasis" style="font-size:.6rem">
                    <span v-if="peLojas.custoFolhaRateada > 0">Folha sem loja ({{ fmt(peLojas.custoFolhaRateada) }}) rateada por nº de funcionários; </span>
                    demais custos sem loja ({{ fmt(peLojas.custoDemaisRateado) }}) pelo faturamento.
                  </div>
                </div>
              </v-expand-transition>
            </template>
          </v-card-text>
        </v-card>
      </v-col>
      <v-col cols="12" md="6">
        <!-- DRE — mesmo tratamento visual do Ponto de Equilíbrio -->
        <v-card rounded="xl" elevation="1" height="100%">
          <v-card-title class="pa-4 pb-2 text-body-1 font-weight-bold d-flex align-center">
            <v-icon icon="mdi-finance" class="mr-2" color="indigo" />
            DRE — {{ calMesLabel }}
            <v-chip v-if="lojaAtualNome" size="x-small" color="indigo" variant="tonal" label class="ml-2">
              {{ lojaAtualNome }}
            </v-chip>
            <v-btn icon size="x-small" variant="text" color="deep-purple"
              @click="analisarCard('DRE do mês', dadosDre)">
              <v-icon>mdi-lightbulb-on-outline</v-icon>
              <v-tooltip activator="parent" location="top">Análise inteligente</v-tooltip>
            </v-btn>
            <v-btn icon="mdi-chevron-left" size="x-small" variant="text" density="comfortable" class="ml-1" @click="mudarMes(-1)" />
            <v-btn icon="mdi-chevron-right" size="x-small" variant="text" density="comfortable" @click="mudarMes(1)" />
            <v-spacer />
            <v-chip v-if="dreView" :color="dreView.resultadoOperacional >= 0 ? 'success' : 'error'" size="small" label>
              {{ dreView.resultadoOperacional >= 0 ? '+' : '' }}{{ fmt(dreView.resultadoOperacional) }}
            </v-chip>
          </v-card-title>

          <v-card-text v-if="carregandoDre" class="d-flex justify-center pa-8">
            <v-progress-circular indeterminate color="indigo" />
          </v-card-text>

          <v-card-text v-else-if="!dreView" class="text-center text-medium-emphasis pa-6">
            <v-icon icon="mdi-chart-line-variant" size="36" class="mb-2" />
            <div class="text-body-2">Sem dados para o período.</div>
          </v-card-text>

          <v-card-text v-else class="pb-2">
            <!-- Indicadores em grade 2x2 -->
            <v-row dense class="mb-3">
              <v-col cols="6">
                <div class="pe-stat">
                  <div class="pe-stat-lbl">Receita líquida</div>
                  <div class="pe-stat-val text-indigo">{{ fmt(dreView.receitaLiquida) }}</div>
                </div>
              </v-col>
              <v-col cols="6">
                <div class="pe-stat">
                  <div class="pe-stat-lbl">CMV</div>
                  <div class="pe-stat-val text-warning">{{ fmt(dreView.cmv) }}</div>
                </div>
              </v-col>
              <v-col cols="6">
                <div class="pe-stat">
                  <div class="pe-stat-lbl">Margem bruta</div>
                  <div class="pe-stat-val text-deep-purple">{{ dreView.margemBruta }}%</div>
                </div>
              </v-col>
              <v-col cols="6">
                <div class="pe-stat" :class="dreView.resultadoOperacional >= 0 ? 'pe-stat--ok' : 'pe-stat--warn'">
                  <div class="pe-stat-lbl">Resultado operacional</div>
                  <div class="pe-stat-val" :class="dreView.resultadoOperacional >= 0 ? 'text-success' : 'text-error'">
                    {{ dreView.resultadoOperacional >= 0 ? '+' : '' }}{{ fmt(dreView.resultadoOperacional) }}
                  </div>
                </div>
              </v-col>
            </v-row>

            <canvas ref="dreCanvas" height="80" style="width:100%" />
          </v-card-text>

          <v-card-actions class="pa-2 pt-0">
            <v-btn variant="text" size="small" color="indigo" to="/financeiro/dre" append-icon="mdi-arrow-right">
              Ver DRE completo
            </v-btn>
          </v-card-actions>
        </v-card>

      </v-col>
    </v-row>

    <!-- Metas do mês por loja: no ritmo atual, bate a meta? -->
    <v-row v-if="projLojas && projLojas.lojas.length" class="mt-3">
      <v-col cols="12">
        <v-card rounded="xl" elevation="1">
          <v-card-title class="pa-4 pb-2 text-body-1 font-weight-bold d-flex align-center flex-wrap ga-2">
            <v-icon icon="mdi-speedometer" class="mr-1" color="deep-purple" />
            Metas do mês — no ritmo atual
            <v-btn icon size="x-small" variant="text" color="deep-purple"
              @click="analisarCard('Metas do mês por loja', dadosMetasLojas)">
              <v-icon>mdi-lightbulb-on-outline</v-icon>
              <v-tooltip activator="parent" location="top">Análise inteligente</v-tooltip>
            </v-btn>
            <v-chip v-if="projLojas.noRitmo" size="small" color="success" variant="tonal">
              {{ projLojas.noRitmo }} no ritmo
            </v-chip>
            <v-chip v-if="projLojas.foraRitmo" size="small" color="error" variant="tonal">
              {{ projLojas.foraRitmo }} fora do ritmo
            </v-chip>
            <v-spacer />
            <span class="text-caption text-medium-emphasis">faltam {{ projLojas.diasRestantes }} dia(s)</span>
          </v-card-title>
          <v-card-text>
            <v-row dense>
              <v-col v-for="l in projLojas.lojas" :key="l.lojaId" cols="12" md="6">
                <v-card variant="tonal" :color="!l.temMeta ? 'grey' : l.vaiBater ? 'success' : 'error'" rounded="lg" class="pa-3">
                  <div class="d-flex align-center mb-1">
                    <v-icon :icon="!l.temMeta ? 'mdi-store-outline' : l.vaiBater ? 'mdi-check-bold' : 'mdi-alert'" class="mr-1" size="18" />
                    <span class="text-body-1 font-weight-bold">{{ l.loja }}</span>
                    <v-spacer />
                    <v-chip v-if="l.temMeta" size="small" :color="l.vaiBater ? 'success' : 'error'" variant="flat">
                      {{ l.vaiBater ? 'bate a meta' : 'NÃO bate' }}
                    </v-chip>
                    <v-chip v-else size="small" variant="tonal">sem meta definida</v-chip>
                  </div>
                  <div class="text-body-2">
                    Realizado <b>R$ {{ fmtNum(l.realizado) }}</b>
                    <template v-if="l.temMeta">
                      de R$ {{ fmtNum(l.meta) }} <span class="text-medium-emphasis">({{ l.percentAtual }}%)</span>
                    </template>
                  </div>
                  <div v-if="l.temMeta" class="text-body-2">
                    Projeção do mês: <b>R$ {{ fmtNum(l.projecao) }}</b>
                    <span class="text-medium-emphasis">({{ l.percentProjecao }}% da meta)</span>
                  </div>
                  <div v-if="l.temMeta && l.falta > 0" class="text-caption mt-1">
                    Falta R$ {{ fmtNum(l.falta) }} — vender <b>R$ {{ fmtNum(l.porDia) }}/dia</b> nos dias restantes.
                  </div>
                </v-card>
              </v-col>
            </v-row>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>

    <!-- FAIXA: Metas de venda diária + capital de giro -->
    <v-row class="mt-1" dense>
      <v-col cols="12" md="4" v-if="metas && metas.metaDiariaOperacional > 0">
        <v-card rounded="xl" elevation="1" color="teal-lighten-5" height="100%">
              <v-card-text class="pa-3">
                <div class="d-flex align-center mb-1" style="gap:6px">
                  <v-icon icon="mdi-store-outline" color="teal-darken-2" size="18" />
                  <span class="text-caption font-weight-medium">Meta/dia · Operacional</span>
                </div>
                <div class="text-h6 font-weight-bold text-teal-darken-3">{{ fmt(metas.metaDiariaOperacional) }}</div>
                <div class="text-caption text-medium-emphasis">
                  p/ cobrir R$ {{ fmtMil(metas.despesasOperacionaisMes) }}/mês
                </div>
              </v-card-text>
            </v-card>
      </v-col>
      <v-col cols="12" md="4" v-if="metas && metas.metaDiariaFinanciamentos > 0">
        <v-card rounded="xl" elevation="1" color="deep-orange-lighten-5" height="100%">
              <v-card-text class="pa-3">
                <div class="d-flex align-center mb-1" style="gap:6px">
                  <v-icon icon="mdi-bank-outline" color="deep-orange-darken-2" size="18" />
                  <span class="text-caption font-weight-medium">Meta/dia · Financiamentos</span>
                </div>
                <div class="text-h6 font-weight-bold text-deep-orange-darken-3">{{ fmt(metas.metaDiariaFinanciamentos) }}</div>
                <div class="text-caption text-medium-emphasis">
                  p/ cobrir R$ {{ fmtMil(metas.financiamentosMes) }}/mês
                </div>
              </v-card-text>
            </v-card>
      </v-col>

      <!-- Necessidade de capital de giro do mês -->
      <v-col cols="12" md="4" v-if="capitalGiro">
        <v-card rounded="xl" elevation="1" height="100%"
          :color="capitalGiro.necessidadeCapitalGiro > 0 ? 'amber-lighten-5' : 'green-lighten-5'">
          <v-card-text class="pa-3">
            <div class="d-flex align-center mb-1" style="gap:6px">
              <v-icon icon="mdi-cash-sync"
                :color="capitalGiro.necessidadeCapitalGiro > 0 ? 'amber-darken-3' : 'green-darken-2'" size="18" />
              <span class="text-caption font-weight-medium">Necessidade de capital de giro · {{ calMesLabel }}</span>
              <v-spacer />
              <v-btn icon size="x-small" variant="text" color="deep-orange-darken-2"
                @click="analisarCard('Metas diárias e capital de giro', dadosCaixa)">
                <v-icon size="18">mdi-lightbulb-on-outline</v-icon>
                <v-tooltip activator="parent" location="top">Análise inteligente</v-tooltip>
              </v-btn>
            </div>
            <div class="d-flex align-baseline flex-wrap" style="gap:6px 12px">
              <span class="text-h5 font-weight-bold"
                :class="capitalGiro.necessidadeCapitalGiro > 0 ? 'text-amber-darken-4' : 'text-green-darken-3'">
                {{ fmt(capitalGiro.necessidadeCapitalGiro) }}
              </span>
              <span class="text-subtitle-1 font-weight-medium"
                :class="capitalGiro.necessidadeCapitalGiro > 0 ? 'text-amber-darken-3' : 'text-green-darken-2'">
                {{ fmt(capitalGiroDia) }}/dia
              </span>
            </div>
            <div class="text-caption text-medium-emphasis mt-1">
              Compra de estoque R$ {{ fmtMil(capitalGiro.estoqueAPagarMes) }}
              − custo das vendas previstas R$ {{ fmtMil(capitalGiro.cmvPrevisto) }}
            </div>
            <div class="text-caption mt-1"
              :class="capitalGiro.necessidadeCapitalGiro > 0 ? 'text-amber-darken-3' : 'text-green-darken-2'">
              {{ capitalGiro.necessidadeCapitalGiro > 0
                ? 'Comprando mais estoque do que vende — a diferença vem de capital de giro.'
                : 'Vendas cobrem a reposição de estoque do mês.' }}
            </div>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>

    <!-- Indicadores: Margem de Contribuição + CMV + Curva ABC -->
    <v-row class="mt-3">
      <v-col cols="12" md="4">
        <v-card rounded="xl" elevation="1">
          <v-card-text class="d-flex align-center pa-4">
            <v-avatar color="deep-purple" size="48" class="mr-3">
              <v-icon icon="mdi-percent-outline" color="white" size="26" />
            </v-avatar>
            <div class="flex-grow-1">
              <div class="text-caption text-medium-emphasis">Índice de Margem de Contribuição — {{ calMesLabel }}</div>
              <div class="text-h5 font-weight-bold text-deep-purple">
                {{ pe ? pe.percentualMargemContribuicao + '%' : '--' }}
              </div>
              <div class="text-caption text-medium-emphasis">
                {{ pe ? fmt(pe.margemContribuicao) + ' de contribuição' : 'sem vendas no mês' }}
              </div>
            </div>
            <v-btn icon size="x-small" variant="text" color="deep-purple" class="mr-1"
              @click.stop="analisarCard('Margem de Contribuição', dadosMargem)">
              <v-icon>mdi-lightbulb-on-outline</v-icon>
              <v-tooltip activator="parent" location="top">Análise inteligente</v-tooltip>
            </v-btn>
            <v-progress-circular v-if="pe" :model-value="Math.min(pe.percentualMargemContribuicao, 100)"
              :size="52" :width="6" color="deep-purple">
              <span class="text-caption font-weight-bold">{{ Math.round(pe.percentualMargemContribuicao) }}%</span>
            </v-progress-circular>
          </v-card-text>
        </v-card>
      </v-col>

      <v-col cols="12" md="4">
        <v-card rounded="xl" elevation="1">
          <v-card-text class="d-flex align-center pa-4">
            <v-avatar color="orange-darken-2" size="48" class="mr-3">
              <v-icon icon="mdi-cart-arrow-down" color="white" size="26" />
            </v-avatar>
            <div class="flex-grow-1">
              <div class="text-caption text-medium-emphasis">Custo da Mercadoria Vendida (CMV) — {{ calMesLabel }}</div>
              <div class="text-h5 font-weight-bold text-orange-darken-2">
                {{ dreView ? fmt(dreView.cmv) : 'R$ --' }}
              </div>
              <div class="text-caption text-medium-emphasis">
                {{ dreView && dreView.receitaLiquida > 0
                  ? Math.round(dreView.cmv / dreView.receitaLiquida * 100) + '% da receita líquida'
                  : 'sem receita no mês' }}
              </div>
            </div>
            <v-btn icon size="x-small" variant="text" color="orange-darken-2" class="mr-1"
              @click.stop="analisarCard('CMV do mês', dadosCmv)">
              <v-icon>mdi-lightbulb-on-outline</v-icon>
              <v-tooltip activator="parent" location="top">Análise inteligente</v-tooltip>
            </v-btn>
            <v-progress-circular v-if="dreView && dreView.receitaLiquida > 0"
              :model-value="Math.min(dreView.cmv / dreView.receitaLiquida * 100, 100)"
              :size="52" :width="6" color="orange-darken-2">
              <span class="text-caption font-weight-bold">{{ Math.round(dreView.cmv / dreView.receitaLiquida * 100) }}%</span>
            </v-progress-circular>
          </v-card-text>
        </v-card>
      </v-col>

      <!-- Curva ABC — card pequeno -->
      <v-col cols="12" md="4">
        <v-card rounded="xl" elevation="1" to="/estoque/curva-abc">
          <v-card-text class="d-flex align-center pa-4">
            <v-avatar color="deep-orange" size="48" class="mr-3">
              <v-icon icon="mdi-chart-bar-stacked" color="white" size="26" />
            </v-avatar>
            <div class="flex-grow-1">
              <div class="text-caption text-medium-emphasis">Curva ABC de Produtos</div>
              <div class="text-body-2 font-weight-medium mt-1">
                {{ curvaAbc.length ? curvaAbc.length + ' produtos vendidos' : 'sem vendas no período' }}
              </div>
              <div v-if="curvaAbc.length" class="d-flex ga-1 mt-1">
                <v-chip size="x-small" color="success" variant="tonal" label>A: {{ abcResumo.A }}</v-chip>
                <v-chip size="x-small" color="warning" variant="tonal" label>B: {{ abcResumo.B }}</v-chip>
                <v-chip size="x-small" color="error" variant="tonal" label>C: {{ abcResumo.C }}</v-chip>
              </div>
            </div>
            <v-btn icon size="x-small" variant="text" color="deep-orange" class="mr-1"
              @click.stop.prevent="analisarCard('Curva ABC de Produtos', dadosCurvaAbc)">
              <v-icon>mdi-lightbulb-on-outline</v-icon>
              <v-tooltip activator="parent" location="top">Análise inteligente</v-tooltip>
            </v-btn>
            <v-icon icon="mdi-chevron-right" color="grey" />
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>

    <!-- FAIXA: Agendas do mês (Vendas · A Pagar · A Receber, mesma altura) -->
    <v-row class="mt-3">
      <v-col cols="12" md="4">
        <v-card rounded="xl" elevation="1" height="100%">
          <v-card-title class="pa-4 pb-2 text-body-1 font-weight-bold d-flex align-center">
            <v-icon icon="mdi-calendar-month-outline" class="mr-2" color="success" />
            Vendas — {{ calMesLabel }}
            <v-btn icon="mdi-chevron-left" size="x-small" variant="text" density="comfortable" class="ml-1" @click="mudarMes(-1)" />
            <v-btn icon="mdi-chevron-right" size="x-small" variant="text" density="comfortable" @click="mudarMes(1)" />
            <v-spacer />
            <v-chip v-if="totalMesVendas > 0" color="success" size="small" label>{{ fmt(totalMesVendas) }}</v-chip>
          </v-card-title>
          <v-card-text class="pt-1">
            <div v-if="carregando" class="d-flex justify-center pa-6">
              <v-progress-circular indeterminate color="success" />
            </div>
            <template v-else>
              <div class="dash-cal-head">
                <span v-for="(d, i) in ['D','S','T','Q','Q','S','S']" :key="i">{{ d }}</span>
              </div>
              <div class="dash-cal-grid">
                <div v-for="(cel, i) in celasVendas" :key="i" class="dash-cal-cell"
                  :class="{
                    'dash-cal-empty': !cel.dia,
                    'dash-cal-hoje': cel.dia === diaHoje && mesOffset === 0,
                    'dash-cal-vend': cel.total > 0,
                    'dash-cal-sel-v': cel.dia === diaSelecionadoV && cel.total > 0,
                  }"
                  @click="cel.total > 0 && (diaSelecionadoV = cel.dia)">
                  <template v-if="cel.dia">
                    <div class="dash-cal-num">{{ cel.dia }}</div>
                    <div v-if="cel.total > 0" class="dash-cal-val dash-cal-val-v">{{ fmtCel(cel.total) }}</div>
                  </template>
                </div>
              </div>

              <div v-if="vendasDoDia" class="mt-2 d-flex align-center dash-cal-resumo">
                <div class="text-caption font-weight-bold">
                  {{ String(diaSelecionadoV).padStart(2, '0') }}/{{ String(mesNum).padStart(2, '0') }}
                </div>
                <v-spacer />
                <v-chip size="small" color="success" variant="tonal" label class="mr-1">
                  {{ vendasDoDia.qtd }} venda{{ vendasDoDia.qtd !== 1 ? 's' : '' }}
                </v-chip>
                <span class="text-body-2 font-weight-bold text-success">{{ fmt(vendasDoDia.total) }}</span>
                <span class="text-caption text-medium-emphasis ml-2">TM {{ fmt(vendasDoDia.ticket) }}</span>
              </div>
              <div v-else class="text-caption text-medium-emphasis text-center mt-2">
                Toque num dia com venda. Sem vendas em {{ String(diaSelecionadoV).padStart(2,'0') }}/{{ String(mesNum).padStart(2,'0') }}.
              </div>
            </template>
          </v-card-text>

          <v-card-actions class="pa-2 pt-0">
            <v-btn variant="text" size="small" color="success" append-icon="mdi-arrow-right"
              :to="vendasDoDia
                ? { path: '/pdv/vendas', query: { data: dataSelecionadaISOV } }
                : '/pdv/vendas'">
              {{ vendasDoDia
                ? `Ver dia ${String(diaSelecionadoV).padStart(2,'0')}/${String(mesNum).padStart(2,'0')}`
                : 'Ver todas' }}
            </v-btn>
          </v-card-actions>
        </v-card>
      </v-col>

      <!-- Contas a Pagar — Agenda do mês -->
      <v-col cols="12" md="4">
        <v-card rounded="xl" elevation="1" height="100%">
          <v-card-title class="pa-4 pb-2 text-body-1 font-weight-bold d-flex align-center">
            <v-icon icon="mdi-calendar-month-outline" class="mr-2" color="error" />
            Contas a Pagar — {{ calMesLabel }}
            <v-btn icon="mdi-chevron-left" size="x-small" variant="text" density="comfortable" class="ml-1" @click="mudarMes(-1)" />
            <v-btn icon="mdi-chevron-right" size="x-small" variant="text" density="comfortable" @click="mudarMes(1)" />
            <v-spacer />
            <v-chip v-if="totalMesPagar > 0" color="error" size="small" label>{{ fmt(totalMesPagar) }}</v-chip>
          </v-card-title>

          <v-card-text class="pt-1">
            <div v-if="carregandoCP" class="d-flex justify-center pa-6">
              <v-progress-circular indeterminate color="error" />
            </div>
            <template v-else>
              <div class="dash-cal-head">
                <span v-for="(d, i) in ['D','S','T','Q','Q','S','S']" :key="i">{{ d }}</span>
              </div>
              <div class="dash-cal-grid">
                <div v-for="(cel, i) in celasCalendario" :key="i" class="dash-cal-cell"
                  :class="{
                    'dash-cal-empty': !cel.dia,
                    'dash-cal-hoje': cel.dia === diaHoje && mesOffset === 0,
                    'dash-cal-tem': cel.total > 0,
                    'dash-cal-venc': cel.vencido,
                    'dash-cal-sel': cel.dia === diaSelecionado && cel.total > 0,
                  }"
                  @click="cel.total > 0 && (diaSelecionado = cel.dia)">
                  <template v-if="cel.dia">
                    <div class="dash-cal-num">{{ cel.dia }}</div>
                    <div v-if="cel.total > 0" class="dash-cal-val">{{ fmtCel(cel.total) }}</div>
                  </template>
                </div>
              </div>

              <div v-if="contasDoDia.length" class="mt-2">
                <div class="text-caption font-weight-bold mb-1">
                  {{ String(diaSelecionado).padStart(2, '0') }}/{{ String(mesNum).padStart(2, '0') }} —
                  {{ contasDoDia.length }} conta(s)
                </div>
                <v-list density="compact" class="pa-0" style="max-height: 120px; overflow-y: auto">
                  <v-list-item v-for="c in contasDoDia" :key="c.id" class="px-2" min-height="34">
                    <template #prepend>
                      <v-icon :icon="c.vencido ? 'mdi-alert-circle' : 'mdi-clock-outline'"
                        :color="c.vencido ? 'error' : 'warning'" size="16" class="mr-1" />
                    </template>
                    <v-list-item-title class="text-caption">{{ c.descricao }}</v-list-item-title>
                    <template #append>
                      <span class="text-caption font-weight-bold text-error">{{ fmt(c.saldo) }}</span>
                    </template>
                  </v-list-item>
                </v-list>
              </div>
              <div v-else class="text-caption text-medium-emphasis text-center mt-2">
                Toque num dia com valor para ver as contas. Nada a pagar em {{ String(diaSelecionado).padStart(2,'0') }}/{{ String(mesNum).padStart(2,'0') }}.
              </div>
            </template>
          </v-card-text>

          <v-card-actions class="pa-2 pt-0">
            <v-btn variant="text" size="small" color="error" append-icon="mdi-arrow-right"
              :to="contasDoDia.length
                ? { path: '/financeiro/contas-pagar', query: { data: dataSelecionadaISO } }
                : '/financeiro/contas-pagar'">
              {{ contasDoDia.length
                ? `Ver dia ${String(diaSelecionado).padStart(2,'0')}/${String(mesNum).padStart(2,'0')}`
                : 'Ver todas' }}
            </v-btn>
          </v-card-actions>
        </v-card>
      </v-col>

      <!-- Contas a Receber — Agenda do mês -->
      <v-col cols="12" md="4">
        <v-card rounded="xl" elevation="1" height="100%">
          <v-card-title class="pa-4 pb-2 text-body-1 font-weight-bold d-flex align-center">
            <v-icon icon="mdi-calendar-month-outline" class="mr-2" color="success" />
            Contas a Receber — {{ calMesLabel }}
            <v-btn icon="mdi-chevron-left" size="x-small" variant="text" density="comfortable" class="ml-1" @click="mudarMes(-1)" />
            <v-btn icon="mdi-chevron-right" size="x-small" variant="text" density="comfortable" @click="mudarMes(1)" />
            <v-spacer />
            <v-chip v-if="totalMesReceber > 0" color="success" size="small" label>{{ fmt(totalMesReceber) }}</v-chip>
          </v-card-title>

          <v-card-text class="pt-1">
            <div v-if="carregandoCR" class="d-flex justify-center pa-6">
              <v-progress-circular indeterminate color="success" />
            </div>
            <template v-else>
              <div class="dash-cal-head">
                <span v-for="(d, i) in ['D','S','T','Q','Q','S','S']" :key="i">{{ d }}</span>
              </div>
              <div class="dash-cal-grid">
                <div v-for="(cel, i) in celasReceber" :key="i" class="dash-cal-cell"
                  :class="{
                    'dash-cal-empty': !cel.dia,
                    'dash-cal-hoje': cel.dia === diaHoje && mesOffset === 0,
                    'dash-cal-vend': cel.total > 0,
                    'dash-cal-sel-v': cel.dia === diaSelecionadoR && cel.total > 0,
                  }"
                  @click="cel.total > 0 && (diaSelecionadoR = cel.dia)">
                  <template v-if="cel.dia">
                    <div class="dash-cal-num">{{ cel.dia }}</div>
                    <div v-if="cel.total > 0" class="dash-cal-val dash-cal-val-v">{{ fmtCel(cel.total) }}</div>
                  </template>
                </div>
              </div>

              <div v-if="receberDoDia.length" class="mt-2">
                <div class="text-caption font-weight-bold mb-1">
                  {{ String(diaSelecionadoR).padStart(2, '0') }}/{{ String(mesNum).padStart(2, '0') }} —
                  {{ receberDoDia.length }} conta(s)
                </div>
                <v-list density="compact" class="pa-0" style="max-height: 120px; overflow-y: auto">
                  <v-list-item v-for="c in receberDoDia" :key="c.id" class="px-2" min-height="34">
                    <template #prepend>
                      <v-icon :icon="c.vencido ? 'mdi-alert-circle' : 'mdi-clock-outline'"
                        :color="c.vencido ? 'error' : 'success'" size="16" class="mr-1" />
                    </template>
                    <v-list-item-title class="text-caption">{{ c.descricao }}</v-list-item-title>
                    <template #append>
                      <span class="text-caption font-weight-bold text-success">{{ fmt(c.saldo) }}</span>
                    </template>
                  </v-list-item>
                </v-list>
              </div>
              <div v-else class="text-caption text-medium-emphasis text-center mt-2">
                Toque num dia com valor para ver as contas. Nada a receber em {{ String(diaSelecionadoR).padStart(2,'0') }}/{{ String(mesNum).padStart(2,'0') }}.
              </div>
            </template>
          </v-card-text>

          <v-card-actions class="pa-2 pt-0">
            <v-btn variant="text" size="small" color="success" append-icon="mdi-arrow-right"
              :to="receberDoDia.length
                ? { path: '/financeiro/contas-receber', query: { data: dataSelecionadaISOR } }
                : '/financeiro/contas-receber'">
              {{ receberDoDia.length
                ? `Ver dia ${String(diaSelecionadoR).padStart(2,'0')}/${String(mesNum).padStart(2,'0')}`
                : 'Ver todas' }}
            </v-btn>
          </v-card-actions>
        </v-card>
      </v-col>
    </v-row>

    <!-- FAIXA: Planejamento anual + Margem por categoria -->
    <v-row class="mt-1">
      <v-col cols="12" md="6">
        <v-card rounded="xl" elevation="1" height="100%">
          <v-card-title class="pa-4 pb-2 text-body-1 font-weight-bold d-flex align-center">
            <v-icon icon="mdi-calendar-month-outline" class="mr-2" color="blue-darken-2" />
            Planejamento — {{ anoAtual }}
            <v-btn icon size="x-small" variant="text" color="deep-purple"
              @click="analisarCard('Planejamento anual', dadosPlanejamento)">
              <v-icon>mdi-lightbulb-on-outline</v-icon>
              <v-tooltip activator="parent" location="top">Análise inteligente</v-tooltip>
            </v-btn>
            <v-spacer />
            <v-btn size="x-small" variant="tonal" color="blue-darken-2" to="/relatorios/planejamento-anual">
              Ver
            </v-btn>
          </v-card-title>

          <v-card-text v-if="!planejamento" class="text-center text-medium-emphasis pa-6">
            <v-icon icon="mdi-chart-timeline-variant-shimmer" size="36" class="mb-2" color="blue-lighten-3" />
            <div class="text-body-2">Nenhum planejamento para {{ anoAtual }}.</div>
            <v-btn class="mt-3" size="small" variant="tonal" color="blue-darken-2" to="/relatorios/planejamento-anual">
              Criar Planejamento
            </v-btn>
          </v-card-text>

          <div v-else class="pa-3 pt-0">
            <div v-for="item in planejamento.meses" :key="item.mes" class="mb-2">
              <div class="d-flex align-center mb-1">
                <span class="text-caption text-medium-emphasis flex-grow-1">{{ item.nomeMes }}</span>
                <span class="text-caption font-weight-bold"
                  :class="item.realizado >= item.meta ? 'text-success' : item.mes <= mesAtualNum ? 'text-warning' : ''">
                  {{ item.realizado > 0 ? fmt(item.realizado) : '—' }}
                </span>
              </div>
              <v-progress-linear
                :model-value="item.meta > 0 ? Math.min((item.realizado / item.meta) * 100, 100) : 0"
                :color="item.realizado >= item.meta ? 'success' : item.mes <= mesAtualNum ? 'warning' : 'blue-lighten-3'"
                height="5" rounded
              />
            </div>
            <v-divider class="my-2" />
            <div class="d-flex justify-space-between text-caption">
              <span class="text-medium-emphasis">Realizado YTD</span>
              <span class="font-weight-bold text-blue-darken-2">{{ fmt(planejamento.totalRealizado) }}</span>
            </div>
          </div>

          <!-- Mini calendário de compras (aproveita o espaço em branco) -->
          <div class="px-3 pb-3 pt-1">
            <v-divider class="mb-2" />
            <div class="d-flex align-center mb-2">
              <v-icon icon="mdi-calendar-check" size="16" color="success" class="mr-1" />
              <span class="text-caption font-weight-bold">Melhores dias de compra</span>
              <v-spacer />
              <v-btn icon="mdi-chevron-left" size="x-small" variant="text" density="comfortable" @click="mudarMesCal(-1)" />
              <span class="text-caption font-weight-medium text-capitalize" style="min-width:74px;text-align:center">
                {{ calNomeMes }}/{{ String(calAno).slice(2) }}
              </span>
              <v-btn icon="mdi-chevron-right" size="x-small" variant="text" density="comfortable" @click="mudarMesCal(1)" />
            </div>
            <v-select v-model="fornecedorId" :items="fornecedorOpcoes" item-title="nome" item-value="id"
              label="Fornecedor" variant="outlined" density="compact" hide-details class="mb-2"
              prepend-inner-icon="mdi-truck-outline" @update:model-value="carregarCalendario" />
            <div v-if="calLoading" class="text-center py-2">
              <v-progress-circular indeterminate size="20" color="success" />
            </div>
            <template v-else-if="calendario">
              <div class="dash-cal-grid dash-cal-head-row">
                <div v-for="(w, i) in ['dom','seg','ter','qua','qui','sex','sáb']" :key="i" class="dash-cal-head">{{ w }}</div>
              </div>
              <div class="dash-cal-grid">
                <template v-for="(c, i) in calCells" :key="i">
                  <div v-if="c.blank" class="dash-cal-blank"></div>
                  <div v-else class="dash-cal-cell" :class="'cal-'+c.nivel" :title="tipDia(c)">
                    <div class="dash-cal-num">{{ c.dia }}</div>
                    <div class="dash-cal-val">{{ vk(c.total) }}</div>
                  </div>
                </template>
              </div>
              <div v-if="calendario.faixa" class="text-caption text-medium-emphasis d-flex align-start ga-1 mt-2">
                <v-icon icon="mdi-information-outline" size="13" class="mt-1" />
                <span>Fornecedor irregular: o boleto vence entre <b>~{{ calendario.prazoMin }}</b> e <b>~{{ calendario.prazoMax }}</b> dias após a compra — a cor usa o pior caso da faixa.</span>
              </div>
              <div class="text-caption mt-2 d-flex align-start ga-1">
                <v-icon icon="mdi-cart-check" size="14" color="success" class="mt-1" />
                <span>Comprar nos dias: <b class="text-success">{{ (calendario.melhoresDiasCompra || []).slice(0, 10).join(', ') || '—' }}</b>
                  <span class="text-medium-emphasis">({{ calendario.faixa ? 'boleto cai em dia leve · prazo ~'+calendario.prazoMin+'–'+calendario.prazoMax+'d' : 'boleto cai em dia leve · prazo ~'+calendario.prazoMedio+'d' }})</span></span>
              </div>
              <div class="text-caption d-flex align-start ga-1">
                <v-icon icon="mdi-alert" size="14" color="error" class="mt-1" />
                <span>Evitar comprar em: <b class="text-error">{{ (calendario.diasEvitarCompra || []).length ? calendario.diasEvitarCompra.join(', ') : 'nenhum dia crítico' }}</b></span>
              </div>
            </template>
          </div>
        </v-card>
      </v-col>
      <v-col cols="12" md="6">
        <v-card rounded="xl" elevation="1" height="100%"
          v-if="margemCats && margemCats.categorias.length">
          <v-card-title class="pa-4 pb-1 text-body-1 font-weight-bold d-flex align-center">
            <v-icon icon="mdi-tag-percent-outline" class="mr-2" color="teal" />
            Margem por categoria
            <v-spacer />
            <v-chip size="small" color="teal" variant="tonal" label>Média {{ margemCats.margemMedia }}%</v-chip>
          </v-card-title>
          <v-card-text class="pt-1">
            <div class="text-caption text-medium-emphasis mb-3">
              Últimos {{ margemCats.dias }} dias · margem de contribuição (já tira o custo do produto)
            </div>
            <div v-for="c in margemCats.categorias" :key="c.categoria" class="mb-2">
              <div class="d-flex align-center justify-space-between text-body-2">
                <span class="text-truncate" style="max-width:52%">{{ c.categoria }}</span>
                <span class="d-flex align-center" style="gap:8px">
                  <span class="text-caption text-medium-emphasis">{{ c.pctFaturamento }}% do fat.</span>
                  <strong :class="`text-${corMargem(c.margemPct)}`" style="min-width:48px;text-align:right">
                    {{ c.margemPct }}%
                  </strong>
                </span>
              </div>
              <v-progress-linear :model-value="c.margemPct" :color="corMargem(c.margemPct)"
                height="5" rounded class="mt-1" />
            </div>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>

    <!-- Vendas por Colaborador -->
    <v-row class="mt-2">
      <v-col cols="12">
        <v-card rounded="xl" elevation="1">
          <v-card-title class="pa-4 pb-2 text-body-1 font-weight-bold d-flex align-center">
            <v-icon icon="mdi-account-group-outline" class="mr-2" color="teal" />
            Vendas por Colaborador — {{ calMesLabel }}
            <v-btn icon size="x-small" variant="text" color="deep-purple"
              @click="analisarCard('Vendas por Colaborador', dadosColaborador)">
              <v-icon>mdi-lightbulb-on-outline</v-icon>
              <v-tooltip activator="parent" location="top">Análise inteligente</v-tooltip>
            </v-btn>
            <v-btn icon="mdi-chevron-left" size="x-small" variant="text" density="comfortable" class="ml-1" @click="mudarMes(-1)" />
            <v-btn icon="mdi-chevron-right" size="x-small" variant="text" density="comfortable" @click="mudarMes(1)" />
            <v-spacer />
            <v-btn icon size="x-small" variant="text" @click="periodoColaborador = periodoColaborador === 'mes' ? 'hoje' : 'mes'">
              <v-icon>{{ periodoColaborador === 'mes' ? 'mdi-calendar-month' : 'mdi-calendar-today' }}</v-icon>
              <v-tooltip activator="parent">{{ periodoColaborador === 'mes' ? 'Ver hoje' : 'Ver mês' }}</v-tooltip>
            </v-btn>
          </v-card-title>

          <v-card-text v-if="carregandoColab" class="d-flex justify-center pa-8">
            <v-progress-circular indeterminate color="teal" />
          </v-card-text>

          <div v-else-if="vendasColaborador.length === 0" class="text-center text-medium-emphasis pa-6">
            <v-icon icon="mdi-account-off-outline" size="36" class="mb-2" />
            <div class="text-body-2">Nenhuma venda registrada no período.</div>
          </div>

          <div v-else class="pa-3 pt-0">
            <div
              v-for="(v, i) in vendasColaborador"
              :key="v.usuarioId"
              class="mb-3"
            >
              <div class="d-flex align-center mb-1">
                <v-avatar :color="coresColab[i % coresColab.length]" size="28" class="mr-2">
                  <span class="text-caption font-weight-bold text-white">
                    {{ iniciais(v.nome) }}
                  </span>
                </v-avatar>
                <span class="text-body-2 font-weight-medium flex-grow-1">{{ v.nome }}</span>
                <span class="text-body-2 font-weight-bold ml-2">{{ fmt(v.totalVendido) }}</span>
              </div>
              <div class="d-flex align-center gap-2">
                <v-progress-linear
                  :model-value="(v.totalVendido / vendasColaborador[0].totalVendido) * 100"
                  :color="coresColab[i % coresColab.length]"
                  height="6"
                  rounded
                  class="flex-grow-1"
                />
                <span class="text-caption text-medium-emphasis" style="min-width:44px;text-align:right">
                  {{ v.qtdVendas }} vda{{ v.qtdVendas !== 1 ? 's' : '' }}
                </span>
              </div>
            </div>

            <!-- Ticket médio total -->
            <v-divider class="my-2" />
            <div class="d-flex justify-space-between text-caption text-medium-emphasis">
              <span>Ticket médio geral</span>
              <span class="font-weight-bold text-teal">{{ fmt(ticketMedioGeral) }}</span>
            </div>
          </div>
        </v-card>
      </v-col>
    </v-row>

    <!-- Movimento por loja (dia da semana × hora) -->
    <v-row class="mt-2">
      <v-col cols="12">
        <v-card rounded="xl" elevation="1">
          <v-card-title class="pa-4 pb-1 text-body-1 font-weight-bold d-flex align-center flex-wrap">
            <v-icon icon="mdi-clock-time-four-outline" class="mr-2" color="teal" />
            Dias e horários de maior movimento
            <v-btn icon size="x-small" variant="text" color="deep-purple"
              @click="analisarCard('Dias e horários de maior movimento', dadosMovimento)">
              <v-icon>mdi-lightbulb-on-outline</v-icon>
              <v-tooltip activator="parent" location="top">Análise inteligente</v-tooltip>
            </v-btn>
            <v-spacer />
            <v-btn-toggle v-model="periodoMov" mandatory density="compact" rounded="lg" color="teal">
              <v-btn :value="7" size="small">7d</v-btn>
              <v-btn :value="30" size="small">30d</v-btn>
              <v-btn :value="90" size="small">90d</v-btn>
              <v-btn :value="180" size="small">180d</v-btn>
            </v-btn-toggle>
          </v-card-title>
          <v-card-text>
            <div v-if="carregandoMov" class="d-flex justify-center pa-6">
              <v-progress-circular indeterminate color="teal" />
            </div>
            <div v-else-if="!lojasMovimento.length" class="text-center text-medium-emphasis pa-6">
              Sem vendas no período.
            </div>
            <!-- Legenda -->
            <div v-if="lojasMovimento.length" class="d-flex align-center flex-wrap gap-4 mb-3 text-caption text-medium-emphasis">
              <div class="d-flex align-center gap-1">
                <span>Menos</span>
                <span class="leg-cel" style="background:rgba(0,150,136,0.15)" />
                <span class="leg-cel" style="background:rgba(0,150,136,0.45)" />
                <span class="leg-cel" style="background:rgba(0,150,136,0.7)" />
                <span class="leg-cel" style="background:rgba(0,150,136,1)" />
                <span>Mais vendas</span>
              </div>
              <div class="d-flex align-center gap-1">
                <span class="leg-cel heat-peak" style="background:rgba(0,150,136,0.7)" />
                <span>Dia e horário de maior movimento</span>
              </div>
              <div class="d-flex align-center gap-1">
                <span class="rank-badge rank-1">1º</span>
                <span>Ranking dos dias por movimento (1º = mais movimentado)</span>
              </div>
            </div>

            <v-row>
              <v-col v-for="loja in lojasMovimento" :key="loja.localEstoqueId" cols="12" md="6">
                <div class="d-flex align-center justify-space-between mb-1">
                  <span class="font-weight-bold text-body-2">{{ loja.nome }}</span>
                  <span class="text-caption text-medium-emphasis">{{ loja.totalVendas }} vendas · {{ fmt(loja.faturamento) }}</span>
                </div>
                <div class="d-flex flex-wrap gap-1 mb-2">
                  <v-chip size="x-small" color="primary" variant="tonal" prepend-icon="mdi-calendar-star">
                    Dia: <b class="ml-1">{{ loja.picoDia.label }}</b>&nbsp;· {{ loja.picoDia.vendas }}
                  </v-chip>
                  <v-chip v-if="loja.picoHora" size="x-small" color="deep-orange" variant="tonal" prepend-icon="mdi-clock-alert-outline">
                    Horário: <b class="ml-1">{{ loja.picoHora.label }}</b>&nbsp;· {{ loja.picoHora.vendas }}
                  </v-chip>
                </div>

                <!-- Gráfico de barras: vendas por horário -->
                <div class="text-caption text-medium-emphasis mb-1">Vendas por horário</div>
                <div class="barras mb-3">
                  <div v-for="b in loja.barras" :key="b.h" class="barra-col" :title="`${b.h}h — ${b.v} venda(s)`">
                    <div class="barra-bar" :class="{ 'barra-peak': b.peak }"
                      :style="{ height: (b.v ? Math.max(3, b.pct * 0.62) : 0) + 'px' }" />
                    <div class="barra-h">{{ b.h }}</div>
                  </div>
                </div>

                <!-- Heatmap: dia da semana × hora -->
                <div class="text-caption text-medium-emphasis mb-1">Dia da semana × horário</div>
                <div class="heat-scroll">
                  <table class="heat">
                    <thead>
                      <tr>
                        <th class="heat-corner"></th>
                        <th v-for="col in loja.horas" :key="col.h" :class="{ 'heat-col-peak': col.peak }">{{ col.h }}</th>
                      </tr>
                    </thead>
                    <tbody>
                      <tr v-for="linha in loja.linhas" :key="linha.d">
                        <td class="heat-dia" :class="{ 'heat-dia-peak': linha.isPeak }">
                          <span v-if="linha.rank" class="rank-badge"
                            :class="{ 'rank-1': linha.rank === 1 }"
                            :title="`${linha.rank}º dia de maior movimento — ${linha.total} venda(s)`">{{ linha.rank }}º</span>
                          {{ linha.label }}
                        </td>
                        <td v-for="c in linha.cells" :key="c.h"
                          class="heat-cell" :class="{ 'heat-peak': c.peak }"
                          :style="{ background: c.v ? `rgba(0,150,136,${c.a})` : 'rgba(127,127,127,0.06)', color: c.a > 0.55 ? '#fff' : '' }"
                          :title="`${linha.label} ${c.h}h — ${c.v} venda(s)`">
                          {{ c.v || '' }}
                        </td>
                      </tr>
                    </tbody>
                  </table>
                </div>
              </v-col>
            </v-row>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>

    <!-- FAIXA: Prioridade — Margem × Faturamento -->
    <v-row class="mt-2">
      <v-col cols="12">
        <v-card rounded="xl" elevation="1">
          <v-card-title class="pa-4 pb-1 text-body-1 font-weight-bold d-flex align-center flex-wrap ga-2">
            <v-icon icon="mdi-scatter-plot" class="mr-1" color="deep-purple" />
            Prioridade — Margem × Faturamento
            <v-btn icon size="x-small" variant="text" color="deep-purple" class="ml-1"
              :loading="carregandoAnalise" @click="abrirAnalise">
              <v-icon>mdi-lightbulb-on-outline</v-icon>
              <v-tooltip activator="parent" location="top">Análise inteligente + sugestão</v-tooltip>
            </v-btn>
            <v-spacer />
            <span class="text-caption text-medium-emphasis">{{ mesAtual }} · venda − custo atual</span>
          </v-card-title>

          <!-- Diálogo: leitura analítica por IA -->
          <v-dialog v-model="dialogAnalise" max-width="640" scrollable>
            <v-card rounded="xl">
              <v-card-title class="d-flex align-center pa-4 pb-2 text-body-1 font-weight-bold">
                <v-icon icon="mdi-lightbulb-on-outline" color="deep-purple" class="mr-2" />
                Análise — {{ analiseTitulo }}
                <v-spacer />
                <v-btn icon="mdi-close" variant="text" size="small" @click="dialogAnalise = false" />
              </v-card-title>
              <v-card-text>
                <div v-if="carregandoAnalise" class="d-flex flex-column align-center pa-6 ga-3">
                  <v-progress-circular indeterminate color="deep-purple" />
                  <span class="text-caption text-medium-emphasis">Analisando os dados do período…</span>
                </div>
                <div v-else-if="erroAnalise" class="text-error text-body-2">{{ erroAnalise }}</div>
                <div v-else class="analise-md text-body-2" v-html="analiseHtml" />
              </v-card-text>
              <v-card-actions v-if="!carregandoAnalise && analiseTexto" class="px-4 pb-3">
                <span class="text-caption text-medium-emphasis">Gerado por IA{{ analiseModelo ? ' · ' + analiseModelo : '' }}</span>
                <v-spacer />
                <v-btn variant="tonal" color="deep-purple" size="small" @click="refazerAnalise">Refazer</v-btn>
              </v-card-actions>
            </v-card>
          </v-dialog>
          <v-card-text>
            <div v-if="carregandoRentab" class="d-flex justify-center pa-8">
              <v-progress-circular indeterminate color="deep-purple" />
            </div>
            <div v-else-if="!rentabPrior.length" class="text-center text-medium-emphasis pa-6">
              Sem vendas no mês para comparar.
            </div>
            <template v-else>
              <div class="d-flex flex-wrap ga-3 mb-2 text-caption text-medium-emphasis">
                <span class="d-flex align-center ga-1"><span class="prio-dot" style="background:#ef5350" /> Corrigir margem — fatura muito, margem baixa</span>
                <span class="d-flex align-center ga-1"><span class="prio-dot" style="background:#4caf50" /> Proteger — fatura muito, margem boa</span>
                <span class="d-flex align-center ga-1"><span class="prio-dot" style="background:#42a5f5" /> Crescer — margem boa, fatura pouco</span>
                <span class="d-flex align-center ga-1"><span class="prio-dot" style="background:#bdbdbd" /> Avaliar — fatura pouco, margem baixa</span>
              </div>
              <canvas ref="rentabCanvas" height="280" style="width:100%" />

              <v-data-table :headers="rentabHeaders" :items="rentabPrior" density="compact" hover
                :items-per-page="-1" hide-default-footer class="mt-3"
                :sort-by="[{ key: 'prioRank', order: 'asc' }, { key: 'faturamento', order: 'desc' }]">
                <template #item.faturamento="{ item }">R$ {{ fmtNum(item.faturamento) }}</template>
                <template #item.participacaoPct="{ item }">{{ item.participacaoPct.toFixed(1) }}%</template>
                <template #item.margemValor="{ item }">
                  <span class="font-weight-bold" :class="item.margemValor >= 0 ? 'text-success' : 'text-error'">R$ {{ fmtNum(item.margemValor) }}</span>
                </template>
                <template #item.margemPct="{ item }">
                  <v-chip size="small" label variant="tonal"
                    :color="item.margemPct >= 40 ? 'success' : item.margemPct >= 20 ? 'warning' : 'error'">
                    {{ item.margemPct.toFixed(1) }}%
                  </v-chip>
                </template>
                <template #item.prioridade="{ item }">
                  <v-chip size="small" label :color="item.prioCor" variant="flat">{{ item.prioridade }}</v-chip>
                </template>
              </v-data-table>
            </template>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, watch, onMounted, nextTick } from 'vue'
import { useAuthStore } from '@/stores/auth'
import api from '@/composables/useApi'

const auth = useAuthStore()
const peCanvas = ref<HTMLCanvasElement>()
const dreCanvas = ref<HTMLCanvasElement>()
const carregando = ref(true)

const dataHoje = new Date().toLocaleDateString('pt-BR', {
  weekday: 'long', year: 'numeric', month: 'long', day: 'numeric'
})
// Saudação conforme a hora do dia (antes ficava "Bom dia" fixo).
const saudacao = (() => {
  const h = new Date().getHours()
  if (h < 12) return 'Bom dia'
  if (h < 18) return 'Boa tarde'
  return 'Boa noite'
})()
const mesAtual = new Date().toLocaleDateString('pt-BR', { month: 'long', year: 'numeric' })
const mesAtualNum = new Date().getMonth() + 1
const anoAtual = new Date().getFullYear()

// ── Planejamento Anual ───────────────────────────────────────────────────────
const MESES_PT = ['Jan','Fev','Mar','Abr','Mai','Jun','Jul','Ago','Set','Out','Nov','Dez']
interface PlanejamentoData {
  totalMeta: number; totalRealizado: number
  meses: { mes: number; nomeMes: string; meta: number; realizado: number }[]
}
const planejamento = ref<PlanejamentoData | null>(null)

async function carregarPlanejamento() {
  if (!auth.empresaId) return
  try {
    const res = await api.get<PlanejamentoData>('/relatorios/planejamento-anual', {
      params: { empresaId: auth.empresaId, ano: anoAtual, localEstoqueId: auth.lojaAtualId }
    })
    planejamento.value = res.data
  } catch { planejamento.value = null }
}

const fmt = (v: number) => 'R$ ' + (v ?? 0).toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const fmtNum = (v: number) => (v ?? 0).toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })

// ── Mini calendário de compras (recalcula mês a mês) ───────────────────────────
const calAno = ref(anoAtual)
const calMes = ref(new Date().getMonth() + 1)
const calendario = ref<any>(null)
const calLoading = ref(false)
const calNomeMes = computed(() => MESES_PT[calMes.value - 1])

// Fornecedores (com prazo de cada um) para o seletor — compra pelo fornecedor exato.
const fornecedores = ref<any[]>([])
const fornecedorId = ref<string | null>(null)
const fornecedorOpcoes = computed(() => [
  { id: null, nome: 'Média geral (todos)' },
  ...fornecedores.value.map(f => ({ id: f.id, nome: `${f.nome} (~${f.prazoMedio}d)` })),
])
async function carregarFornecedores() {
  if (!auth.empresaId) return
  try {
    const r = await api.get('/relatorios/planejamento-anual/fornecedores-prazo', {
      params: { empresaId: auth.empresaId },
    })
    fornecedores.value = r.data ?? []
  } catch { fornecedores.value = [] }
}

async function carregarCalendario() {
  if (!auth.empresaId) return
  calLoading.value = true
  try {
    const r = await api.get('/relatorios/planejamento-anual/calendario-compras', {
      params: {
        empresaId: auth.empresaId, ano: calAno.value, mes: calMes.value,
        fornecedorId: fornecedorId.value || undefined,
      },
    })
    calendario.value = r.data
  } catch { calendario.value = null }
  finally { calLoading.value = false }
}

function mudarMesCal(delta: number) {
  let m = calMes.value + delta, a = calAno.value
  if (m < 1) { m = 12; a-- } else if (m > 12) { m = 1; a++ }
  calMes.value = m; calAno.value = a
  carregarCalendario()
}

// Monta o calendário alinhado por dia da semana (células em branco antes do dia 1).
const calCells = computed(() => {
  const dias = calendario.value?.dias
  if (!dias) return [] as any[]
  const primeiroDiaSemana = new Date(calAno.value, calMes.value - 1, 1).getDay() // 0=domingo
  return [...Array.from({ length: primeiroDiaSemana }, () => ({ blank: true })), ...dias]
})
// Valor curto por célula (R$ xk) — vazio quando não há boleto no dia.
const vk = (v: number) => v >= 1000
  ? 'R$' + (v / 1000).toFixed(1).replace('.', ',') + 'k'
  : (v > 0 ? 'R$' + Math.round(v) : '')

// Tooltip do dia: mostra o vencimento (dia único ou faixa, p/ fornecedor irregular).
function tipDia(d: any) {
  if (d.nivel === 'passado') return 'já passou'
  const faixa = calendario.value?.faixa
    ? ` (pode variar ${d.vencIniDia}/${d.vencIniMes}–${d.vencFimDia}/${d.vencFimMes})` : ''
  return d.total > 0
    ? `comprar dia ${d.dia} → vence ~${d.vencDia}/${d.vencMes}${faixa} · R$ ${fmtNum(d.total)} nesse dia`
    : `comprar dia ${d.dia} → vence ~${d.vencDia}/${d.vencMes}${faixa} · dia leve`
}

// Resumo de metas por loja (no ritmo / fora do ritmo) — só para gestor
const projLojas = ref<any>(null)
async function carregarProjLojas() {
  try {
    const r = await api.get('/dashboard/projecao-lojas', { params: { empresaId: auth.empresaId } })
    projLojas.value = r.data
  } catch { projLojas.value = null }
}
const fmtData = (v: string) => v ? new Date(v).toLocaleDateString('pt-BR') : '-'
const iniciais = (nome: string) => nome.split(' ').slice(0, 2).map(p => p[0]).join('').toUpperCase()

const coresColab = ['teal', 'indigo', 'deep-purple', 'blue', 'cyan', 'green', 'orange']

interface ResumoData {
  vendasHoje: number
  pedidosAbertos: number
  aReceberVencido: number
  produtosSemEstoque: number
}
const resumo = ref<ResumoData | null>(null)

const cards = computed(() => [
  { titulo: 'Vendas hoje', valor: resumo.value ? fmt(resumo.value.vendasHoje) : 'R$ --', icon: 'mdi-cash-multiple', cor: 'success', to: '/pdv/vendas' },
  { titulo: 'Pedidos abertos', valor: resumo.value ? String(resumo.value.pedidosAbertos) : '--', icon: 'mdi-truck-delivery-outline', cor: 'info', to: '/compras' },
  { titulo: 'A receber (venc.)', valor: resumo.value ? fmt(resumo.value.aReceberVencido) : 'R$ --', icon: 'mdi-calendar-clock', cor: 'warning', to: '/financeiro/contas-receber' },
  { titulo: 'Produtos s/ estoque', valor: resumo.value ? String(resumo.value.produtosSemEstoque) : '--', icon: 'mdi-package-variant-remove', cor: 'error', to: '/estoque' },
])

async function carregarResumo() {
  if (!auth.empresaId) return
  try {
    const res = await api.get<ResumoData>('/dashboard/resumo', { params: { empresaId: auth.empresaId, localEstoqueId: auth.lojaAtualId } })
    resumo.value = res.data
  } catch { resumo.value = null }
}

// ── Ponto de Equilíbrio ───────────────────────────────────────────────────────
interface PeData {
  totalCustosFixos: number
  receitaTotal: number
  margemContribuicao: number
  percentualMargemContribuicao: number
  margemEstimada?: boolean
  pontoEquilibrio: number
  financiamentoMes?: number
  pontoEquilibrioOperacional?: number
  faturamentoMes: number
  percentualAtingido: number
  peAtingido: boolean
  lucroAcimaPE: number
  detalhesCustosFixos: { categoria: string; total: number }[]
}

const pe = ref<PeData | null>(null)
const carregandoPe = ref(true)

// Metas de venda diária (cobrir despesas operacionais / financiamentos)
interface MetasDiarias {
  percentualMargemContribuicao: number
  despesasOperacionaisMes: number
  financiamentosMes: number
  metaDiariaOperacional: number
  metaDiariaFinanciamentos: number
}
const metas = ref<MetasDiarias | null>(null)
async function carregarMetas() {
  if (!auth.empresaId) return
  try {
    const res = await api.get<MetasDiarias>('/financeiro/ponto-equilibrio/metas-diarias', {
      params: { empresaId: auth.empresaId, ano: anoRef.value, mes: mesNum.value, localEstoqueId: auth.lojaAtualId }
    })
    metas.value = res.data
  } catch { metas.value = null }
}

// Margem de contribuição por categoria (últimos 90 dias)
interface MargemCat { categoria: string; receita: number; margem: number; margemPct: number; pctFaturamento: number }
interface MargemCatData { dias: number; margemMedia: number; categorias: MargemCat[] }
const margemCats = ref<MargemCatData | null>(null)
async function carregarMargemCats() {
  if (!auth.empresaId) return
  try {
    const res = await api.get<MargemCatData>('/financeiro/ponto-equilibrio/margem-categorias', {
      params: { empresaId: auth.empresaId, dias: 90, localEstoqueId: auth.lojaAtualId }
    })
    margemCats.value = res.data
  } catch { margemCats.value = null }
}
function corMargem(pct: number) {
  return pct >= 65 ? 'success' : pct >= 55 ? 'warning' : 'error'
}

// Necessidade de capital de giro (compra de estoque − custo das vendas previstas)
interface CapitalGiro {
  estoqueAPagarMes: number
  vendasPrevistas: number
  cmvPrevisto: number
  necessidadeCapitalGiro: number
}
const capitalGiro = ref<CapitalGiro | null>(null)
const capitalGiroDia = computed(() => {
  if (!capitalGiro.value) return 0
  const dias = new Date(anoRef.value, mesRef.value + 1, 0).getDate()   // dias do mês
  return capitalGiro.value.necessidadeCapitalGiro / dias
})
async function carregarCapitalGiro() {
  if (!auth.empresaId) return
  try {
    const res = await api.get<CapitalGiro>('/financeiro/ponto-equilibrio/capital-giro', {
      params: { empresaId: auth.empresaId, ano: anoRef.value, mes: mesNum.value, localEstoqueId: auth.lojaAtualId }
    })
    capitalGiro.value = res.data
  } catch { capitalGiro.value = null }
}

async function carregarPe() {
  if (!auth.empresaId) { carregandoPe.value = false; return }
  try {
    const res = await api.get<PeData>('/financeiro/ponto-equilibrio', {
      params: { empresaId: auth.empresaId, ano: anoRef.value, mes: mesNum.value }
    })
    pe.value = res.data
    await nextTick()
    renderizarGraficoPe()
  } catch { /* estado vazio */ } finally {
    carregandoPe.value = false
  }
}

// ── Ponto de Equilíbrio por loja ──────────────────────────────────────────────
interface PeLoja {
  lojaId: string
  loja: string
  faturamentoMes: number
  custosFixos: number
  percentualMargemContribuicao: number
  margemEstimada?: boolean
  pontoEquilibrio: number
  pontoEquilibrioOperacional: number
  financiamentoMes: number
  percentualAtingido: number
  peAtingido: boolean
  lucroAcimaPE: number
  faltaAtingir: number
  funcionarios: number
}
interface PeLojasData {
  totalCustosFixos: number
  custoCompartilhado: number
  custoFolhaRateada: number
  custoDemaisRateado: number
  totalFuncionarios: number
  lojas: PeLoja[]
}
const peLojas = ref<PeLojasData | null>(null)
const mostrarPeLojas = ref(false)
async function carregarPeLojas() {
  if (!auth.empresaId) return
  try {
    const res = await api.get<PeLojasData>('/financeiro/ponto-equilibrio/por-lojas', {
      params: { empresaId: auth.empresaId, ano: anoRef.value, mes: mesNum.value }
    })
    peLojas.value = res.data
  } catch { peLojas.value = null }
}

// Nome da loja selecionada no topo (null = Todas as lojas)
const lojaAtualNome = computed(() =>
  (auth.lojas ?? []).find((l: any) => l.id === auth.lojaAtualId)?.nome ?? null)

// PE exibido no card principal: se há loja selecionada no topo, mostra o PE DELA
// (vindo do por-lojas); em "Todas as lojas", o consolidado.
const peView = computed<PeData | null>(() => {
  const loja = auth.lojaAtualId
  if (loja && peLojas.value) {
    const l = peLojas.value.lojas.find(x => x.lojaId === loja)
    if (l) return {
      totalCustosFixos: l.custosFixos,
      receitaTotal: l.faturamentoMes,
      margemContribuicao: 0,
      percentualMargemContribuicao: l.percentualMargemContribuicao,
      margemEstimada: l.margemEstimada,
      pontoEquilibrio: l.pontoEquilibrio,
      pontoEquilibrioOperacional: l.pontoEquilibrioOperacional,
      financiamentoMes: l.financiamentoMes,
      faturamentoMes: l.faturamentoMes,
      percentualAtingido: l.percentualAtingido,
      peAtingido: l.peAtingido,
      lucroAcimaPE: l.lucroAcimaPE,
      detalhesCustosFixos: [{ categoria: 'Custos fixos', total: l.custosFixos }],
    }
  }
  return pe.value
})
watch(peView, async () => { await nextTick(); renderizarGraficoPe() })

let _peTry = 0
function renderizarGraficoPe() {
  const canvas = peCanvas.value
  if (!canvas || !peView.value) return
  const ctx = canvas.getContext('2d')
  if (!ctx) return
  // No load inicial o layout ainda não fluiu e offsetWidth=0; re-tenta no próximo frame.
  if (canvas.offsetWidth === 0) {
    if (_peTry++ < 30) requestAnimationFrame(renderizarGraficoPe)
    return
  }
  _peTry = 0
  const d = peView.value
  const cats = d.detalhesCustosFixos.length ? d.detalhesCustosFixos : [{ categoria: 'Custos Fixos', total: d.totalCustosFixos }]
  const labels = ['Faturamento', 'PE', ...cats.map(c => c.categoria)]
  const valores = [d.faturamentoMes, d.pontoEquilibrio, ...cats.map(c => c.total)]
  const cores = [d.peAtingido ? '#4caf50' : '#ab47bc', '#ef5350', ...cats.map(() => '#78909c')]
  const W = canvas.offsetWidth || 260; const H = 90
  canvas.width = W; canvas.height = H
  const barW = Math.floor((W - 20) / labels.length) - 4
  const maxV = Math.max(...valores, 1); const maxBarH = H - 28
  ctx.clearRect(0, 0, W, H)
  labels.forEach((label, i) => {
    const x = 10 + i * (barW + 4)
    const barH = Math.round((valores[i] / maxV) * maxBarH)
    ctx.fillStyle = cores[i]
    ctx.beginPath(); ctx.roundRect(x, H - 20 - barH, barW, barH, [3, 3, 0, 0]); ctx.fill()
    ctx.fillStyle = '#9e9e9e'; ctx.font = '8px sans-serif'; ctx.textAlign = 'center'
    ctx.fillText(label.length > 8 ? label.slice(0, 7) + '…' : label, x + barW / 2, H - 6)
  })
}

// ── Contas a Pagar — Agenda do mês ───────────────────────────────────────────
interface ContaPagar {
  id: string; descricao: string; saldo: number; dataVencimento: string
  status: string; parcela: number; totalParcelas: number; vencido: boolean
}
const contasMes = ref<ContaPagar[]>([])
const carregandoCP = ref(true)

// Mês exibido nos calendários (navegável com as setas). Os demais cards do
// dashboard continuam no mês atual fixo (mesAtual).
const _hoje = new Date()
const diaHoje = _hoje.getDate()
const mesOffset = ref(0)
const _refDate = computed(() => new Date(_hoje.getFullYear(), _hoje.getMonth() + mesOffset.value, 1))
const anoRef = computed(() => _refDate.value.getFullYear())
const mesRef = computed(() => _refDate.value.getMonth())
const mesNum = computed(() => mesRef.value + 1)
const calMesLabel = computed(() =>
  _refDate.value.toLocaleDateString('pt-BR', { month: 'long', year: 'numeric' }))
async function mudarMes(delta: number) {
  mesOffset.value += delta
  await Promise.all([
    carregarVendasMes(), carregarContasMes(), carregarReceberMes(),
    carregarPe(), carregarPeLojas(), carregarDre(), carregarDreLojas(), carregarVendasColaborador(),
    carregarMetas(), carregarCapitalGiro(),
  ])
}
const diaSelecionado = ref(diaHoje)
const dataSelecionadaISO = computed(() =>
  `${anoRef.value}-${String(mesNum.value).padStart(2, '0')}-${String(diaSelecionado.value).padStart(2, '0')}`)

const fmtMil = (v: number) =>
  v >= 1000 ? (v / 1000).toFixed(1).replace('.', ',') + 'k' : Math.round(v).toString()

// Valor exato (com centavos, sem "R$") para as células dos calendários — sem arredondar.
const fmtCel = (v: number) =>
  (v ?? 0).toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })

const totalMesPagar = computed(() => contasMes.value.reduce((s, c) => s + c.saldo, 0))

// Agrupa por dia do mês { dia: { total, vencido, itens } }
const contasPorDia = computed(() => {
  const map: Record<number, { total: number; vencido: boolean; itens: ContaPagar[] }> = {}
  for (const c of contasMes.value) {
    const d = new Date(String(c.dataVencimento).slice(0, 10) + 'T12:00:00')
    if (d.getMonth() !== mesRef.value || d.getFullYear() !== anoRef.value) continue
    const dia = d.getDate()
    if (!map[dia]) map[dia] = { total: 0, vencido: false, itens: [] }
    map[dia].total += c.saldo
    map[dia].itens.push(c)
    if (c.vencido) map[dia].vencido = true
  }
  return map
})

// Células do calendário (com espaços em branco antes do 1º dia)
const celasCalendario = computed(() => {
  const primeiroDiaSemana = new Date(anoRef.value, mesRef.value, 1).getDay()   // 0=Dom
  const diasNoMes = new Date(anoRef.value, mesRef.value + 1, 0).getDate()
  const cells: { dia: number | null; total: number; vencido: boolean }[] = []
  for (let i = 0; i < primeiroDiaSemana; i++) cells.push({ dia: null, total: 0, vencido: false })
  for (let d = 1; d <= diasNoMes; d++) {
    const info = contasPorDia.value[d]
    cells.push({ dia: d, total: info?.total ?? 0, vencido: info?.vencido ?? false })
  }
  return cells
})

const contasDoDia = computed(() => contasPorDia.value[diaSelecionado.value]?.itens ?? [])

async function carregarContasMes() {
  if (!auth.empresaId) { carregandoCP.value = false; return }
  carregandoCP.value = true
  try {
    const inicio = new Date(anoRef.value, mesRef.value, 1).toISOString().slice(0, 10)
    const fim = new Date(anoRef.value, mesRef.value + 1, 0).toISOString().slice(0, 10)
    const res = await api.get<ContaPagar[]>('/contas-pagar', {
      params: { empresaId: auth.empresaId, inicio, fim, localEstoqueId: auth.lojaAtualId }
    })
    // Só o que ainda falta pagar (em aberto / parcial), não cancelado nem quitado.
    contasMes.value = (res.data ?? []).filter(c => c.status !== 'Pago' && c.status !== 'Cancelado')
  } catch { contasMes.value = [] } finally { carregandoCP.value = false }
}

// ── Contas a Receber — Agenda do mês ─────────────────────────────────────────
interface ContaReceber {
  id: string; descricao: string; saldo: number; dataVencimento: string; status: string
}
const receberMes = ref<ContaReceber[]>([])
const carregandoCR = ref(true)
const diaSelecionadoR = ref(diaHoje)
const dataSelecionadaISOR = computed(() =>
  `${anoRef.value}-${String(mesNum.value).padStart(2, '0')}-${String(diaSelecionadoR.value).padStart(2, '0')}`)

const totalMesReceber = computed(() => receberMes.value.reduce((s, c) => s + c.saldo, 0))

const receberPorDia = computed(() => {
  const hojeStr = new Date().toISOString().slice(0, 10)
  const map: Record<number, { total: number; vencido: boolean; itens: (ContaReceber & { vencido: boolean })[] }> = {}
  for (const c of receberMes.value) {
    const d = new Date(String(c.dataVencimento).slice(0, 10) + 'T12:00:00')
    if (d.getMonth() !== mesRef.value || d.getFullYear() !== anoRef.value) continue
    const dia = d.getDate()
    const vencido = String(c.dataVencimento).slice(0, 10) < hojeStr && c.status !== 'Pago'
    if (!map[dia]) map[dia] = { total: 0, vencido: false, itens: [] }
    map[dia].total += c.saldo
    map[dia].itens.push({ ...c, vencido })
    if (vencido) map[dia].vencido = true
  }
  return map
})

const celasReceber = computed(() => {
  const primeiroDiaSemana = new Date(anoRef.value, mesRef.value, 1).getDay()
  const diasNoMes = new Date(anoRef.value, mesRef.value + 1, 0).getDate()
  const cells: { dia: number | null; total: number; vencido: boolean }[] = []
  for (let i = 0; i < primeiroDiaSemana; i++) cells.push({ dia: null, total: 0, vencido: false })
  for (let d = 1; d <= diasNoMes; d++) {
    const info = receberPorDia.value[d]
    cells.push({ dia: d, total: info?.total ?? 0, vencido: info?.vencido ?? false })
  }
  return cells
})

const receberDoDia = computed(() => receberPorDia.value[diaSelecionadoR.value]?.itens ?? [])

async function carregarReceberMes() {
  if (!auth.empresaId) { carregandoCR.value = false; return }
  carregandoCR.value = true
  try {
    const inicio = new Date(anoRef.value, mesRef.value, 1).toISOString().slice(0, 10)
    const fim = new Date(anoRef.value, mesRef.value + 1, 0).toISOString().slice(0, 10)
    const res = await api.get<ContaReceber[]>('/contas-receber', {
      params: { empresaId: auth.empresaId, inicio, fim, localEstoqueId: auth.lojaAtualId }
    })
    receberMes.value = (res.data ?? []).filter(c => c.status !== 'Pago' && c.status !== 'Cancelado')
  } catch { receberMes.value = [] } finally { carregandoCR.value = false }
}

// ── Vendas por Colaborador ───────────────────────────────────────────────────
interface VendaColab {
  usuarioId: string; nome: string; qtdVendas: number
  totalVendido: number; ticketMedio: number
}
const vendasColaborador = ref<VendaColab[]>([])
const carregandoColab = ref(true)
const periodoColaborador = ref<'mes' | 'hoje'>('mes')

const ticketMedioGeral = computed(() => {
  const total = vendasColaborador.value.reduce((s, v) => s + v.totalVendido, 0)
  const qtd = vendasColaborador.value.reduce((s, v) => s + v.qtdVendas, 0)
  return qtd > 0 ? total / qtd : 0
})

async function carregarVendasColaborador() {
  if (!auth.empresaId) { carregandoColab.value = false; return }
  carregandoColab.value = true
  try {
    const hojeStr = new Date().toISOString().slice(0, 10)
    // "Hoje" só faz sentido no mês corrente; navegando para outro mês, usa o mês todo.
    const usarDia = periodoColaborador.value === 'hoje' && mesOffset.value === 0
    const inicio = usarDia
      ? hojeStr
      : new Date(anoRef.value, mesRef.value, 1).toISOString().slice(0, 10)
    const fim = mesOffset.value === 0
      ? hojeStr
      : new Date(anoRef.value, mesRef.value + 1, 0).toISOString().slice(0, 10)

    const [rankingRes, usuariosRes] = await Promise.all([
      api.get<{ usuarioId: string; qtdVendas: number; totalVendido: number; ticketMedio: number }[]>(
        '/relatorios/vendas/por-vendedor',
        { params: { empresaId: auth.empresaId, inicio, fim, localEstoqueId: auth.lojaAtualId } }
      ),
      api.get<{ id: string; nome: string }[]>('/usuarios', { params: { empresaId: auth.empresaId } })
    ])

    const nomeMap = Object.fromEntries(usuariosRes.data.map(u => [u.id, u.nome]))
    vendasColaborador.value = rankingRes.data.map(r => ({
      ...r,
      nome: nomeMap[r.usuarioId] ?? 'Usuário #' + r.usuarioId.slice(0, 6)
    }))
  } catch { vendasColaborador.value = [] } finally { carregandoColab.value = false }
}

watch(periodoColaborador, carregarVendasColaborador)

// ── DRE do Mês ───────────────────────────────────────────────────────────────
interface DreData {
  receitaBruta: number; descontos: number; receitaLiquida: number
  cmv: number; lucroBruto: number; margemBruta: number
  despesasOperacionais: number; despesasPorCategoria: { categoria: string; total: number }[]
  resultadoOperacional: number; margemOperacional: number
}
const dre = ref<DreData | null>(null)
const carregandoDre = ref(true)

const linhasDre = computed(() => {
  if (!dreView.value) return []
  const d = dreView.value
  return [
    { label: 'Receita Bruta', valor: d.receitaBruta, cor: 'text-success', destaque: false },
    { label: '(-) Descontos', valor: -d.descontos, cor: 'text-error', destaque: false, indent: true },
    { label: 'Receita Líquida', valor: d.receitaLiquida, destaque: true, separador: true },
    { label: '(-) CMV', valor: -d.cmv, cor: 'text-warning', destaque: false, indent: true },
    { label: 'Lucro Bruto', valor: d.lucroBruto, destaque: true, separador: true },
    { label: '(-) Despesas Operac.', valor: -d.despesasOperacionais, cor: 'text-error', destaque: false, indent: true },
    { label: 'Resultado Operacional', valor: d.resultadoOperacional, cor: d.resultadoOperacional >= 0 ? 'text-success' : 'text-error', destaque: true, separador: true },
  ] as { label: string; valor: number; cor?: string; destaque?: boolean; separador?: boolean; indent?: boolean; prefixo?: string }[]
})

async function carregarDre() {
  if (!auth.empresaId) { carregandoDre.value = false; return }
  try {
    const res = await api.get<DreData>('/financeiro/dre', {
      params: { empresaId: auth.empresaId, ano: anoRef.value, mes: mesNum.value }
    })
    dre.value = res.data
    await nextTick()
    renderizarGraficoDre()
  } catch { /* vazio */ } finally { carregandoDre.value = false }
}

// ── DRE por loja (para o card refletir a loja selecionada no topo) ────────────
interface DreLoja {
  lojaId: string; loja: string; receita: number; cmv: number; lucroBruto: number
  margemBruta: number; perdas: number; despesasDiretas: number; despesasRateadas: number
  despesasTotal: number; resultado: number; margemLiquida: number
}
const dreLojas = ref<{ lojas: DreLoja[] } | null>(null)
async function carregarDreLojas() {
  if (!auth.empresaId) return
  try {
    const res = await api.get<{ lojas: DreLoja[] }>('/financeiro/dre/por-lojas', {
      params: { empresaId: auth.empresaId, ano: anoRef.value, mes: mesNum.value }
    })
    dreLojas.value = res.data
  } catch { dreLojas.value = null }
}
// DRE exibido — SEMPRE por competência (base do por-lojas), para "Todas" bater com a
// soma das lojas: loja selecionada → DRE dela; "Todas" → soma de todas as lojas.
// (O /financeiro/dre consolidado é regime caixa; fica só como fallback se o por-lojas falhar.)
const dreView = computed<DreData | null>(() => {
  const loja = auth.lojaAtualId
  const todas = dreLojas.value?.lojas ?? []
  const pick = loja ? todas.filter(x => x.lojaId === loja) : todas
  if (pick.length) {
    const soma = (f: (x: DreLoja) => number) => pick.reduce((a, x) => a + (f(x) || 0), 0)
    const receita = soma(x => x.receita)
    const cmv = soma(x => x.cmv)
    const lucroBruto = soma(x => x.lucroBruto)
    const despesas = soma(x => (x.perdas || 0) + x.despesasTotal)
    const resultado = soma(x => x.resultado)
    return {
      receitaBruta: receita, descontos: 0, receitaLiquida: receita,
      cmv, lucroBruto,
      margemBruta: receita > 0 ? Math.round(lucroBruto / receita * 1000) / 10 : 0,
      despesasOperacionais: despesas, despesasPorCategoria: [],
      resultadoOperacional: resultado,
      margemOperacional: receita > 0 ? Math.round(resultado / receita * 1000) / 10 : 0,
    }
  }
  return dre.value
})
watch(dreView, async () => { await nextTick(); renderizarGraficoDre() })

const cardsLucro = computed(() => {
  const d = dreView.value
  const temVenda = !!d && d.receitaLiquida > 0
  const temCusto = temVenda && d!.cmv > 0
  const pct = (v: number) => v.toLocaleString('pt-BR', { maximumFractionDigits: 1 }) + '% das vendas'
  const hoje = new Date()
  const mesAberto = anoRef.value === hoje.getFullYear() && mesNum.value === hoje.getMonth() + 1
  const liquido = d?.resultadoOperacional ?? 0
  return [
    { titulo: 'Markup', icon: 'mdi-tag-arrow-up-outline', cor: 'deep-purple', classe: 'text-deep-purple',
      valor: temCusto ? fmtNum(d!.receitaLiquida / d!.cmv) : '--',
      detalhe: temCusto ? 'vendas ÷ custo dos produtos vendidos' : 'sem vendas no mês' },
    { titulo: 'Lucro bruto', icon: 'mdi-cash-plus', cor: 'teal', classe: 'text-teal',
      valor: temVenda ? fmt(d!.lucroBruto) : 'R$ --',
      detalhe: temVenda ? pct(d!.margemBruta) : 'sem vendas no mês' },
    { titulo: 'Lucro líquido', icon: 'mdi-cash-check', cor: !d ? 'grey' : liquido >= 0 ? 'success' : 'error',
      classe: !d ? '' : liquido >= 0 ? 'text-success' : 'text-error',
      valor: d ? fmt(liquido) : 'R$ --',
      detalhe: (temVenda ? pct(d!.margemOperacional) : 'sem vendas no mês')
        + (mesAberto ? ' · parcial: já conta as despesas do mês todo' : '') },
  ]
})

let _dreTry = 0
function renderizarGraficoDre() {
  const canvas = dreCanvas.value
  if (!canvas || !dreView.value) return
  const ctx = canvas.getContext('2d')
  if (!ctx) return
  if (canvas.offsetWidth === 0) {
    if (_dreTry++ < 30) requestAnimationFrame(renderizarGraficoDre)
    return
  }
  _dreTry = 0
  const d = dreView.value
  const W = canvas.offsetWidth || 400; const H = 80
  canvas.width = W; canvas.height = H

  // Barras horizontais empilhadas: CMV + Lucro bruto = Receita líquida
  const receita = d.receitaLiquida || 1
  const cmvPct = Math.min(d.cmv / receita, 1)
  const lbPct = Math.max(0, Math.min(d.lucroBruto / receita, 1))
  const despPct = Math.min(d.despesasOperacionais / receita, 1)
  const resPos = d.resultadoOperacional >= 0

  const barH = 22; const labelW = 96; const barW = W - labelW - 8

  const drawBar = (y: number, label: string, segments: { pct: number; cor: string }[]) => {
    ctx.fillStyle = '#9e9e9e'; ctx.font = '10px sans-serif'; ctx.textAlign = 'right'
    ctx.fillText(label, labelW - 4, y + barH / 2 + 4)
    let x = labelW
    for (const seg of segments) {
      const w = Math.round(seg.pct * barW)
      if (w <= 0) continue
      ctx.fillStyle = seg.cor
      ctx.beginPath(); ctx.roundRect(x, y, w, barH, 4); ctx.fill()
      x += w
    }
  }

  drawBar(2, 'Receita líq.', [
    { pct: cmvPct, cor: '#ffa726' },
    { pct: lbPct, cor: '#66bb6a' },
  ])
  drawBar(30, 'Lucro bruto', [
    { pct: despPct, cor: '#ef5350' },
    { pct: Math.max(0, (d.lucroBruto - d.despesasOperacionais) / receita), cor: resPos ? '#26a69a' : '#ef9a9a' },
  ])

  // Legenda
  const legenda = [
    { cor: '#ffa726', label: 'CMV' }, { cor: '#66bb6a', label: 'Lucro bruto' },
    { cor: '#ef5350', label: 'Despesas' }, { cor: '#26a69a', label: 'Resultado' }
  ]
  ctx.font = '9px sans-serif'; ctx.textAlign = 'left'
  legenda.forEach((l, i) => {
    const lx = labelW + i * Math.floor(barW / 4)
    ctx.fillStyle = l.cor
    ctx.fillRect(lx, 58, 8, 8)
    ctx.fillStyle = '#9e9e9e'
    ctx.fillText(l.label, lx + 10, 67)
  })
}

// ── Vendas — Agenda do mês ───────────────────────────────────────────────────
interface VendaDia { data: string; qtdVendas: number; totalVendido: number; ticketMedio: number }
const vendasMes = ref<VendaDia[]>([])

const totalMesVendas = computed(() => vendasMes.value.reduce((s, v) => s + v.totalVendido, 0))

const vendasPorDia = computed(() => {
  const map: Record<number, number> = {}
  for (const v of vendasMes.value) {
    const d = new Date(String(v.data).slice(0, 10) + 'T12:00:00')
    if (d.getMonth() !== mesRef.value || d.getFullYear() !== anoRef.value) continue
    map[d.getDate()] = (map[d.getDate()] ?? 0) + v.totalVendido
  }
  return map
})

const celasVendas = computed(() => {
  const primeiroDiaSemana = new Date(anoRef.value, mesRef.value, 1).getDay()
  const diasNoMes = new Date(anoRef.value, mesRef.value + 1, 0).getDate()
  const cells: { dia: number | null; total: number }[] = []
  for (let i = 0; i < primeiroDiaSemana; i++) cells.push({ dia: null, total: 0 })
  for (let d = 1; d <= diasNoMes; d++) cells.push({ dia: d, total: vendasPorDia.value[d] ?? 0 })
  return cells
})

const diaSelecionadoV = ref(diaHoje)
const dataSelecionadaISOV = computed(() =>
  `${anoRef.value}-${String(mesNum.value).padStart(2, '0')}-${String(diaSelecionadoV.value).padStart(2, '0')}`)
const vendasDoDia = computed(() => {
  const entry = vendasMes.value.find(v => {
    const d = new Date(String(v.data).slice(0, 10) + 'T12:00:00')
    return d.getDate() === diaSelecionadoV.value && d.getMonth() === mesRef.value && d.getFullYear() === anoRef.value
  })
  return entry ? { qtd: entry.qtdVendas, total: entry.totalVendido, ticket: entry.ticketMedio } : null
})

async function carregarVendasMes() {
  carregando.value = true
  if (!auth.empresaId) { carregando.value = false; return }
  try {
    const inicio = new Date(anoRef.value, mesRef.value, 1).toISOString().slice(0, 10)
    const fim = new Date(anoRef.value, mesRef.value + 1, 0).toISOString().slice(0, 10)
    const res = await api.get<VendaDia[]>('/relatorios/vendas/diarias', {
      params: { empresaId: auth.empresaId, inicio, fim, localEstoqueId: auth.lojaAtualId }
    })
    vendasMes.value = res.data ?? []
  } catch { vendasMes.value = [] } finally { carregando.value = false }
}

// ── Curva ABC de Produtos ────────────────────────────────────────────────────
interface AbcItem { descricao: string; totalVendido: number; participacao: number; participacaoAcumulada: number; curva: string }
const abcCanvas = ref<HTMLCanvasElement>()
const curvaAbc = ref<AbcItem[]>([])
const carregandoAbc = ref(true)
const abcResumo = computed(() => ({
  A: curvaAbc.value.filter(i => i.curva === 'A').length,
  B: curvaAbc.value.filter(i => i.curva === 'B').length,
  C: curvaAbc.value.filter(i => i.curva === 'C').length,
}))

async function carregarCurvaAbc() {
  if (!auth.empresaId) { carregandoAbc.value = false; return }
  try {
    const inicio = `${anoAtual}-01-01`
    const fim = new Date().toISOString().slice(0, 10)
    const res = await api.get<{ itens: AbcItem[] }>('/estoque/curva-abc', {
      params: { empresaId: auth.empresaId, inicio, fim, localEstoqueId: auth.lojaAtualId }
    })
    curvaAbc.value = res.data.itens ?? []
    await nextTick()
    renderizarCurvaAbc()
  } catch { curvaAbc.value = [] } finally { carregandoAbc.value = false }
}

function renderizarCurvaAbc() {
  const canvas = abcCanvas.value
  if (!canvas || !curvaAbc.value.length) return
  const ctx = canvas.getContext('2d'); if (!ctx) return
  const dados = curvaAbc.value.slice(0, 15)
  const W = canvas.offsetWidth || 800, H = 175
  canvas.width = W; canvas.height = H
  ctx.clearRect(0, 0, W, H)
  const padL = 8, padR = 8, padT = 18, padB = 34
  const areaW = W - padL - padR, areaH = H - padT - padB
  const maxPart = Math.max(...dados.map(d => d.participacao), 1)
  const corCurva = (c: string) => c === 'A' ? '#4caf50' : c === 'B' ? '#ff9800' : '#ef5350'

  // Largura da barra limitada (não estica quando há poucos produtos); o conjunto
  // é centralizado para não ficar tudo amontoado num canto.
  const slot = Math.min(areaW / dados.length, 130)
  const barW = Math.min(slot - 16, 64)
  const offsetX = padL + (areaW - slot * dados.length) / 2

  const cx = (i: number) => offsetX + slot * (i + 0.5)
  const py = (v: number) => padT + areaH - (v / 100) * areaH

  dados.forEach((d, i) => {
    const x = cx(i)
    const bh = Math.max(3, Math.round((d.participacao / maxPart) * areaH))
    ctx.fillStyle = corCurva(d.curva)
    ctx.beginPath(); ctx.roundRect(x - barW / 2, padT + areaH - bh, barW, bh, [4, 4, 0, 0]); ctx.fill()
    // % de participação em cima da barra
    ctx.fillStyle = '#616161'; ctx.font = 'bold 10px sans-serif'; ctx.textAlign = 'center'
    ctx.fillText(Math.round(d.participacao) + '%', x, padT + areaH - bh - 6)
    // nome do produto embaixo
    ctx.fillStyle = '#9e9e9e'; ctx.font = '10px sans-serif'
    const nome = d.descricao.length > 16 ? d.descricao.slice(0, 15) + '…' : d.descricao
    ctx.fillText(nome, x, H - 8)
  })

  // Linha de % acumulado (Pareto) — só desenha com 2+ produtos
  if (dados.length >= 2) {
    ctx.strokeStyle = '#5c6bc0'; ctx.lineWidth = 2; ctx.beginPath()
    dados.forEach((d, i) => i === 0 ? ctx.moveTo(cx(i), py(d.participacaoAcumulada)) : ctx.lineTo(cx(i), py(d.participacaoAcumulada)))
    ctx.stroke()
    dados.forEach((d, i) => { ctx.fillStyle = '#5c6bc0'; ctx.beginPath(); ctx.arc(cx(i), py(d.participacaoAcumulada), 2.5, 0, Math.PI * 2); ctx.fill() })
  }
}

// ── Prioridade: Margem × Faturamento por categoria ───────────────────────────
interface RentabItem {
  categoria: string; faturamento: number; custo: number
  margemValor: number; margemPct: number; participacaoPct: number; quantidade: number
}
const rentabCanvas = ref<HTMLCanvasElement>()
const rentab = ref<RentabItem[]>([])
const carregandoRentab = ref(true)
const rentabHeaders = [
  { title: 'Categoria', key: 'categoria' },
  { title: 'Faturamento', key: 'faturamento', align: 'end' as const },
  { title: 'Part.', key: 'participacaoPct', align: 'end' as const },
  { title: 'Margem (R$)', key: 'margemValor', align: 'end' as const },
  { title: 'Margem %', key: 'margemPct', width: 100, align: 'center' as const },
  { title: 'Prioridade', key: 'prioridade', width: 150, align: 'center' as const },
]

async function carregarRentabilidade() {
  if (!auth.empresaId) { carregandoRentab.value = false; return }
  carregandoRentab.value = true
  try {
    const inicio = new Date(anoAtual, new Date().getMonth(), 1).toISOString().slice(0, 10)
    const fim = new Date().toISOString().slice(0, 10)
    const res = await api.get<{ itens: RentabItem[] }>('/relatorios/estoque/rentabilidade-categoria', {
      params: { empresaId: auth.empresaId, inicio, fim },
    })
    rentab.value = res.data.itens ?? []
  } catch { rentab.value = [] } finally { carregandoRentab.value = false }
}

// Classifica cada categoria em quadrantes pela mediana de faturamento e margem%.
const rentabPrior = computed(() => {
  const items = rentab.value.filter(i => i.faturamento > 0)
  if (!items.length) return [] as (RentabItem & { prioridade: string; prioCor: string; prioRank: number })[]
  const fats = items.map(i => i.faturamento).sort((a, b) => a - b)
  const mgs = items.map(i => i.margemPct).sort((a, b) => a - b)
  const medFat = fats[Math.floor(fats.length / 2)]
  const medMg = mgs[Math.floor(mgs.length / 2)]
  return items.map(i => {
    const altoFat = i.faturamento >= medFat
    const boaMg = i.margemPct >= medMg
    let prioridade = 'Avaliar', prioCor = 'grey', prioRank = 3
    if (altoFat && !boaMg) { prioridade = 'Corrigir margem'; prioCor = 'error'; prioRank = 0 }
    else if (altoFat && boaMg) { prioridade = 'Proteger'; prioCor = 'success'; prioRank = 1 }
    else if (!altoFat && boaMg) { prioridade = 'Crescer'; prioCor = 'info'; prioRank = 2 }
    return { ...i, prioridade, prioCor, prioRank }
  }).sort((a, b) => a.prioRank - b.prioRank || b.faturamento - a.faturamento)
})

let _rtTry = 0
function renderizarRentab() {
  const canvas = rentabCanvas.value
  const items = rentabPrior.value
  if (!canvas || !items.length) return
  const ctx = canvas.getContext('2d'); if (!ctx) return
  if (canvas.offsetWidth === 0) { if (_rtTry++ < 30) requestAnimationFrame(renderizarRentab); return }
  _rtTry = 0
  const ink = getComputedStyle(canvas).color || 'rgba(120,120,120,1)'
  const W = canvas.offsetWidth, H = 280
  canvas.width = W; canvas.height = H
  const padL = 46, padR = 16, padT = 16, padB = 30
  const plotW = W - padL - padR, plotH = H - padT - padB
  ctx.clearRect(0, 0, W, H)
  // Eixo X em escala logarítmica (faturamento é muito concentrado: sem log, as
  // categorias menores ficam todas amontoadas à esquerda).
  const fatVals = items.map(i => i.faturamento)
  const minFat = Math.max(1, Math.min(...fatVals))
  const lMin = Math.log10(minFat), lMax = Math.log10(Math.max(...fatVals) * 1.15)
  const spanX = (lMax - lMin) || 1
  const maxMg = Math.max(20, Math.max(...items.map(i => i.margemPct)) * 1.12)
  const xFat = (v: number) => padL + ((Math.log10(Math.max(v, minFat)) - lMin) / spanX) * plotW
  const yMg = (v: number) => padT + plotH - (v / maxMg) * plotH
  // eixos
  ctx.strokeStyle = 'rgba(127,127,127,0.28)'; ctx.lineWidth = 1
  ctx.beginPath(); ctx.moveTo(padL, padT); ctx.lineTo(padL, padT + plotH); ctx.lineTo(padL + plotW, padT + plotH); ctx.stroke()
  // linhas de mediana (divisão dos quadrantes)
  const fats = items.map(i => i.faturamento).sort((a, b) => a - b)
  const mgs = items.map(i => i.margemPct).sort((a, b) => a - b)
  const medFat = fats[Math.floor(fats.length / 2)], medMg = mgs[Math.floor(mgs.length / 2)]
  ctx.save(); ctx.setLineDash([4, 4]); ctx.strokeStyle = 'rgba(127,127,127,0.4)'
  ctx.beginPath(); ctx.moveTo(xFat(medFat), padT); ctx.lineTo(xFat(medFat), padT + plotH); ctx.stroke()
  ctx.beginPath(); ctx.moveTo(padL, yMg(medMg)); ctx.lineTo(padL + plotW, yMg(medMg)); ctx.stroke()
  ctx.restore()
  // marcas do eixo X (faturamento, escala log: potências de 10)
  const fmtFat = (v: number) => v >= 1000 ? (v / 1000).toLocaleString('pt-BR', { maximumFractionDigits: v >= 10000 ? 0 : 1 }) + 'k' : String(Math.round(v))
  ctx.font = '9px sans-serif'; ctx.textAlign = 'center'
  for (let e = Math.ceil(lMin); e <= Math.floor(lMax); e++) {
    const val = Math.pow(10, e), gx = xFat(val)
    ctx.strokeStyle = 'rgba(127,127,127,0.15)'; ctx.lineWidth = 1
    ctx.beginPath(); ctx.moveTo(gx, padT); ctx.lineTo(gx, padT + plotH); ctx.stroke()
    ctx.fillStyle = ink; ctx.globalAlpha = 0.55
    ctx.fillText('R$ ' + fmtFat(val), gx, padT + plotH + 12)
    ctx.globalAlpha = 1
  }
  // marcas do eixo Y (margem %)
  ctx.fillStyle = ink; ctx.globalAlpha = 0.6; ctx.font = '9px sans-serif'; ctx.textAlign = 'right'
  for (let k = 0; k <= 4; k++) {
    const g = maxMg * k / 4, yy = yMg(g)
    ctx.fillText(Math.round(g) + '%', padL - 5, yy + 3)
  }
  // rótulos de eixo
  ctx.globalAlpha = 0.75; ctx.textAlign = 'left'; ctx.fillText('Margem %', padL + 2, padT + 8)
  ctx.textAlign = 'right'; ctx.fillText('Faturamento (log) →', padL + plotW, padT + 8)
  ctx.globalAlpha = 1
  // bolhas: cor = prioridade, raio ~ margem R$
  const cor: Record<string, string> = { error: '#ef5350', success: '#4caf50', info: '#42a5f5', grey: '#bdbdbd' }
  const maxVal = Math.max(...items.map(i => Math.abs(i.margemValor)), 1)
  for (const i of items) {
    const r = 5 + 13 * Math.sqrt(Math.abs(i.margemValor) / maxVal)
    const x = xFat(i.faturamento), y = yMg(i.margemPct)
    ctx.beginPath(); ctx.fillStyle = (cor[i.prioCor] || '#bdbdbd') + 'cc'
    ctx.arc(x, y, r, 0, Math.PI * 2); ctx.fill()
    ctx.strokeStyle = 'rgba(255,255,255,0.75)'; ctx.lineWidth = 1; ctx.stroke()
    ctx.fillStyle = ink; ctx.globalAlpha = 0.9; ctx.font = '8px sans-serif'; ctx.textAlign = 'center'
    const lbl = i.categoria.length > 13 ? i.categoria.slice(0, 12) + '…' : i.categoria
    ctx.fillText(lbl, x, y - r - 2)
    ctx.globalAlpha = 1
  }
}
watch(rentabPrior, () => requestAnimationFrame(renderizarRentab))

// ── Leitura analítica por IA (OpenAI), sob demanda (clique no ícone 💡) ─────────
// Diálogo compartilhado por todos os cards. A IA responde no papel de um
// administrador sênior/pleno (persona definida no backend).
const dialogAnalise = ref(false)
const carregandoAnalise = ref(false)
const analiseTexto = ref('')
const analiseModelo = ref('')
const analiseTitulo = ref('')
const erroAnalise = ref('')
const _refazer = ref<() => Promise<void>>(async () => {})
function refazerAnalise() { _refazer.value() }
const analiseHtml = computed(() => {
  const esc = (analiseTexto.value || '')
    .replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
  return esc
    .replace(/^\s*#{1,6}\s*(.+?)\s*$/gm, '<h4 class="analise-h">$1</h4>')
    .replace(/\*\*(.+?)\*\*/g, '<strong>$1</strong>')
    .replace(/^\s*[-*]\s+/gm, '• ')
    .replace(/<\/h4>\n/g, '</h4>')
    .replace(/\n/g, '<br>')
})

// Comparativo Margem × Faturamento (endpoint dedicado, com quadrantes).
async function _execRentab() {
  if (!auth.empresaId) return
  carregandoAnalise.value = true; erroAnalise.value = ''; analiseTexto.value = ''
  try {
    const inicio = new Date(anoAtual, new Date().getMonth(), 1).toISOString().slice(0, 10)
    const fim = new Date().toISOString().slice(0, 10)
    const res = await api.get<{ analise: string; modelo?: string }>('/relatorios/estoque/analise-rentabilidade', {
      params: { empresaId: auth.empresaId, inicio, fim },
    })
    analiseTexto.value = res.data.analise || ''
    analiseModelo.value = res.data.modelo || ''
  } catch (e: any) {
    erroAnalise.value = e?.response?.data?.mensagem || 'Não foi possível gerar a análise agora.'
  } finally { carregandoAnalise.value = false }
}
function abrirAnalise() {
  analiseTitulo.value = 'Margem × Faturamento'
  _refazer.value = _execRentab
  dialogAnalise.value = true
  _execRentab()
}

// Análise genérica de qualquer card: envia título + resumo textual dos dados.
async function _execCard(titulo: string, dados: string) {
  carregandoAnalise.value = true; erroAnalise.value = ''; analiseTexto.value = ''
  try {
    const res = await api.post<{ analise: string; modelo?: string }>('/relatorios/analise-card', { titulo, dados })
    analiseTexto.value = res.data.analise || ''
    analiseModelo.value = res.data.modelo || ''
  } catch (e: any) {
    erroAnalise.value = e?.response?.data?.mensagem || 'Não foi possível gerar a análise agora.'
  } finally { carregandoAnalise.value = false }
}
function analisarCard(titulo: string, dadosFn: () => string) {
  const dados = (dadosFn() || '').trim()
  analiseTitulo.value = titulo
  _refazer.value = () => _execCard(titulo, dados)
  dialogAnalise.value = true
  _execCard(titulo, dados)
}

// Resumos textuais dos dados de cada card (o que já está na tela).
function dadosPe() {
  const p = pe.value; if (!p) return ''
  return `Faturamento do mês R$ ${fmtNum(p.faturamentoMes)}; ponto de equilíbrio R$ ${fmtNum(p.pontoEquilibrio)} `
    + `(${p.percentualAtingido}% atingido); contas a pagar do mês R$ ${fmtNum(p.totalCustosFixos)}; `
    + `margem de contribuição ${p.percentualMargemContribuicao}%; `
    + (p.peAtingido ? `lucro acima do PE R$ ${fmtNum(p.lucroAcimaPE)}.` : `falta R$ ${fmtNum(p.pontoEquilibrio - p.faturamentoMes)} para atingir o PE.`)
}
function dadosDre() {
  const d = dreView.value; if (!d) return ''
  return `Receita líquida R$ ${fmtNum(d.receitaLiquida)}; CMV R$ ${fmtNum(d.cmv)}; lucro bruto R$ ${fmtNum(d.lucroBruto)} `
    + `(margem bruta ${d.margemBruta}%); despesas operacionais R$ ${fmtNum(d.despesasOperacionais)}; `
    + `resultado operacional R$ ${fmtNum(d.resultadoOperacional)} (margem operacional ${d.margemOperacional}%).`
}
function dadosMetasLojas() {
  const pl = projLojas.value; if (!pl || !pl.lojas?.length) return ''
  return `Faltam ${pl.diasRestantes} dia(s) para o fim do mês. ` + pl.lojas.map((l: any) =>
    l.temMeta
      ? `${l.loja}: realizado R$ ${fmtNum(l.realizado)} de meta R$ ${fmtNum(l.meta)} (${l.percentAtual}%), `
        + `projeção R$ ${fmtNum(l.projecao)} (${l.percentProjecao}% da meta), ${l.vaiBater ? 'no ritmo de bater' : 'fora do ritmo'}`
        + (l.falta > 0 ? `, falta R$ ${fmtNum(l.falta)} (R$ ${fmtNum(l.porDia)}/dia)` : '')
      : `${l.loja}: realizado R$ ${fmtNum(l.realizado)} (sem meta definida)`
  ).join('. ') + '.'
}
function dadosCaixa() {
  const m = metas.value, c = capitalGiro.value
  let s = ''
  if (m) s += `Meta de venda/dia operacional R$ ${fmtNum(m.metaDiariaOperacional)} (cobrir despesas R$ ${fmtNum(m.despesasOperacionaisMes)}/mês); `
    + `meta/dia financiamentos R$ ${fmtNum(m.metaDiariaFinanciamentos)} (cobrir R$ ${fmtNum(m.financiamentosMes)}/mês). `
  if (c) s += `Necessidade de capital de giro R$ ${fmtNum(c.necessidadeCapitalGiro)} (R$ ${fmtNum(capitalGiroDia.value)}/dia); `
    + `compra de estoque no mês R$ ${fmtNum(c.estoqueAPagarMes)}; CMV previsto R$ ${fmtNum(c.cmvPrevisto)}.`
  return s
}
function dadosMargem() {
  const p = pe.value; if (!p) return ''
  return `Índice de margem de contribuição ${p.percentualMargemContribuicao}% `
    + `(R$ ${fmtNum(p.margemContribuicao)} de contribuição no mês), sobre faturamento de R$ ${fmtNum(p.faturamentoMes)}.`
}
function dadosCmv() {
  const d = dreView.value; if (!d) return ''
  const pct = d.receitaLiquida > 0 ? Math.round(d.cmv / d.receitaLiquida * 100) : 0
  return `Custo da Mercadoria Vendida (CMV) do mês R$ ${fmtNum(d.cmv)} `
    + `(${pct}% da receita líquida de R$ ${fmtNum(d.receitaLiquida)}). `
    + `Lucro bruto R$ ${fmtNum(d.lucroBruto)} (margem bruta ${d.margemBruta}%).`
}
function dadosCurvaAbc() {
  const abc = curvaAbc.value; if (!abc?.length) return ''
  const r = abcResumo.value
  const top = abc.slice(0, 8).map(x =>
    `${x.descricao} (curva ${x.curva}, R$ ${fmtNum(x.totalVendido)}, ${x.participacao}% do fat.)`).join('; ')
  return `Curva ABC de ${abc.length} produtos vendidos — A: ${r.A}, B: ${r.B}, C: ${r.C}. `
    + `Regra de Pareto: os produtos "A" concentram a maior parte do faturamento. Top itens: ${top}.`
}
function dadosColaborador() {
  const vs = vendasColaborador.value; if (!vs.length) return ''
  return `Ticket médio geral R$ ${fmtNum(ticketMedioGeral.value)}. ` + vs.map((v: any) =>
    `${v.nome}: R$ ${fmtNum(v.totalVendido)} em ${v.qtdVendas} venda(s)`).join('; ') + '.'
}
function dadosPlanejamento() {
  const p = planejamento.value; if (!p) return ''
  return `Planejamento ${anoAtual} — realizado no ano R$ ${fmtNum(p.totalRealizado)}. ` + p.meses.map(m =>
    `${m.nomeMes}: realizado R$ ${fmtNum(m.realizado)} / meta R$ ${fmtNum(m.meta)}`).join('; ') + '.'
}
function dadosMovimento() {
  const ls = lojasMovimento.value; if (!ls.length) return ''
  return `Janela de ${periodoMov.value} dias. ` + ls.map((l: any) =>
    `${l.nome}: ${l.totalVendas} vendas, R$ ${fmtNum(l.faturamento)}; dia de pico ${l.picoDia?.label} (${l.picoDia?.vendas} vendas)`
    + (l.picoHora ? `, horário de pico ${l.picoHora.label} (${l.picoHora.vendas} vendas)` : '')).join('. ') + '.'
}

// ResizeObserver: redesenha cada gráfico assim que o canvas ganha tamanho no
// DOM. É a forma robusta de resolver o "gráfico em branco no load inicial"
// (quando o desenho roda antes do layout, com offsetWidth ainda 0).
if (typeof ResizeObserver !== 'undefined') {
  const liga = (getRef: () => HTMLCanvasElement | undefined, render: () => void) => {
    const obs = new ResizeObserver(() => render())
    watch(getRef, (el, old) => {
      if (old) obs.unobserve(old)
      if (el) obs.observe(el)
    }, { immediate: true })
  }
  liga(() => peCanvas.value, renderizarGraficoPe)
  liga(() => dreCanvas.value, renderizarGraficoDre)
  liga(() => abcCanvas.value, renderizarCurvaAbc)
  liga(() => rentabCanvas.value, renderizarRentab)
}

// ── Movimento (dia da semana × hora, por loja) ─────────────────────
const movimento = ref<any>(null)
const carregandoMov = ref(true)
const periodoMov = ref(90)
const diasCurto = ['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb']

async function carregarMovimento() {
  if (!auth.empresaId) { carregandoMov.value = false; return }
  carregandoMov.value = true
  try {
    const r = await api.get('/dashboard/movimento', { params: { empresaId: auth.empresaId, dias: periodoMov.value, localEstoqueId: auth.lojaAtualId } })
    movimento.value = r.data
  } finally { carregandoMov.value = false }
}

watch(periodoMov, carregarMovimento)

const lojasMovimento = computed(() => (movimento.value?.lojas ?? []).map((loja: any) => {
  const hs = loja.porHora.map((h: any) => h.hora)
  const min = hs.length ? Math.min(...hs) : 8
  const max = hs.length ? Math.max(...hs) : 20
  const horas: { h: number; peak: boolean }[] = []
  for (let h = min; h <= max; h++) horas.push({ h, peak: !!loja.picoHora && h === loja.picoHora.hora })
  const map: Record<string, number> = {}
  let mx = 0, maxDia = -1, maxHora = -1
  for (const c of loja.heatmap) {
    map[`${c.dia}-${c.hora}`] = c.vendas
    if (c.vendas > mx) { mx = c.vendas; maxDia = c.dia; maxHora = c.hora }
  }
  const linhas: any[] = []
  for (let d = 0; d < 7; d++) {
    const cells = horas.map(({ h }) => {
      const v = map[`${d}-${h}`] || 0
      return { h, v, a: v ? 0.15 + 0.85 * v / (mx || 1) : 0, peak: d === maxDia && h === maxHora }
    })
    const total = cells.reduce((s, c) => s + c.v, 0)
    linhas.push({ d, label: diasCurto[d], isPeak: d === loja.picoDia.dia, cells, total })
  }
  // Ranking dos dias por movimento (1º = mais vendas). Dias sem venda ficam sem número.
  linhas.filter(l => l.total > 0).sort((a, b) => b.total - a.total)
    .forEach((l, i) => { l.rank = i + 1 })
  // Barras: vendas por horário (usa o mesmo range de horas do heatmap)
  const porHoraMap: Record<number, number> = {}
  let maxBar = 0
  for (const ph of loja.porHora) { porHoraMap[ph.hora] = ph.vendas; if (ph.vendas > maxBar) maxBar = ph.vendas }
  const barras = horas.map(({ h, peak }) => {
    const v = porHoraMap[h] || 0
    return { h, v, pct: maxBar ? v / maxBar * 100 : 0, peak }
  })
  return { ...loja, horas, linhas, barras }
}))

onMounted(async () => {
  await Promise.all([
    carregarResumo(),
    carregarProjLojas(),
    carregarMovimento(),
    carregarVendasMes(),
    carregarPe(),
    carregarPeLojas(),
    carregarContasMes(),
    carregarReceberMes(),
    carregarVendasColaborador(),
    carregarDre(),
    carregarDreLojas(),
    carregarPlanejamento(),
    carregarFornecedores(),
    carregarCalendario(),
    carregarCurvaAbc(),
    carregarMetas(),
    carregarMargemCats(),
    carregarCapitalGiro(),
    carregarRentabilidade(),
  ])
  // Redesenha os gráficos DEPOIS que todos os cards assentaram no DOM. No load
  // inicial os vizinhos trocam de spinner→conteúdo e re-renderizam por cima do
  // canvas (que é imperativo), apagando o desenho feito durante o carregamento.
  await nextTick()
  requestAnimationFrame(() => {
    renderizarGraficoPe()
    renderizarGraficoDre()
    renderizarCurvaAbc()
    renderizarRentab()
  })
})

// Trocar a loja no seletor do topo (auth.lojaAtualId) recarrega todos os cards
// que dependem de loja — o Dashboard inteiro passa a refletir a loja escolhida.
watch(() => auth.lojaAtualId, async () => {
  await Promise.all([
    carregarResumo(),
    carregarMovimento(),
    carregarVendasMes(),
    carregarContasMes(),
    carregarReceberMes(),
    carregarVendasColaborador(),
    carregarPlanejamento(),
    carregarCurvaAbc(),
    carregarMetas(),
    carregarMargemCats(),
    carregarCapitalGiro(),
    carregarPe(),
    carregarPeLojas(),
    carregarDre(),
    carregarDreLojas(),
    carregarRentabilidade(),
  ])
  await nextTick()
  requestAnimationFrame(() => {
    renderizarGraficoPe()
    renderizarGraficoDre()
    renderizarCurvaAbc()
    renderizarRentab()
  })
})
</script>

<style scoped>
.dash-cal-grid { display: grid; grid-template-columns: repeat(7, 1fr); gap: 4px; }
.dash-cal-head-row { margin-bottom: 2px; }
.dash-cal-head { text-align: center; font-size: 0.62rem; text-transform: uppercase; color: rgba(var(--v-theme-on-surface), 0.5); }
.dash-cal-blank { }
.dash-cal-cell { min-height: 44px; display: flex; flex-direction: column; align-items: center; justify-content: center; border-radius: 6px; }
.dash-cal-num { font-size: 0.82rem; font-weight: 700; line-height: 1; }
.dash-cal-val { font-size: 0.58rem; line-height: 1; margin-top: 2px; }
.dash-cal-cell.cal-leve   { background: #E4F3D6; color: #2E5214; }
.dash-cal-cell.cal-medio  { background: #FBECC6; color: #7A5A12; }
.dash-cal-cell.cal-pesado { background: #F7D6D2; color: #8A2318; }
.dash-cal-cell.cal-passado { background: #F3F3F3; color: #C4C4C4; }
.heat-scroll { overflow-x: auto; padding-bottom: 2px; }
.heat { border-collapse: separate; border-spacing: 3px; font-size: 0.68rem; }
.heat th {
  font-weight: 500; color: rgba(var(--v-theme-on-surface), 0.45);
  padding: 0 0 3px; text-align: center; font-size: 0.65rem;
}
.heat-corner { width: 28px; }
.heat-dia {
  font-weight: 600; color: rgba(var(--v-theme-on-surface), 0.6);
  padding-right: 8px; text-align: right; white-space: nowrap; font-size: 0.7rem;
}
.heat-cell {
  width: 24px; min-width: 24px; height: 20px; text-align: center; vertical-align: middle;
  border-radius: 4px; color: rgba(var(--v-theme-on-surface), 0.75);
  transition: transform 0.08s ease;
}
.heat-cell:hover { transform: scale(1.18); cursor: default; position: relative; z-index: 1; }
.heat-peak { outline: 2px solid #ff5722; outline-offset: -1px; font-weight: 700; }
.heat-col-peak { color: #ff5722 !important; font-weight: 700; }
.heat-dia-peak { color: #ff5722 !important; }
.rank-badge {
  display: inline-block; min-width: 18px; padding: 0 3px; margin-right: 3px;
  font-size: 0.62rem; font-weight: 700; line-height: 15px; text-align: center;
  border-radius: 4px; background: rgba(0, 150, 136, 0.15); color: #00897b;
}
.rank-1 { background: #ff5722; color: #fff; }
.leg-cel {
  display: inline-block; width: 14px; height: 14px; border-radius: 3px; vertical-align: middle;
}
.prio-dot {
  display: inline-block; width: 10px; height: 10px; border-radius: 50%; vertical-align: middle;
}
.analise-md { line-height: 1.55; }
.analise-md strong { color: rgb(var(--v-theme-primary)); }
.analise-md .analise-h {
  font-size: 0.95rem; font-weight: 700; margin: 0.7rem 0 0.25rem;
  color: rgb(var(--v-theme-primary));
}
.analise-md .analise-h:first-child { margin-top: 0; }
.barras { display: flex; align-items: flex-end; gap: 3px; height: 72px; }
.barra-col { display: flex; flex-direction: column; align-items: center; justify-content: flex-end; flex: 1 1 0; min-width: 0; height: 100%; }
.barra-bar {
  width: 100%; max-width: 20px; background: rgba(0, 150, 136, 0.75);
  border-radius: 3px 3px 0 0; transition: background 0.1s;
}
.barra-col:hover .barra-bar { background: rgba(0, 150, 136, 1); }
.barra-peak { background: #ff5722 !important; }
.barra-h { font-size: 0.6rem; color: rgba(var(--v-theme-on-surface), 0.45); margin-top: 3px; }
.dash-cal-head {
  display: grid; grid-template-columns: repeat(7, 1fr);
  font-size: 10px; font-weight: 700; color: #9e9e9e; text-align: center; margin-bottom: 4px;
}
.dash-cal-grid { display: grid; grid-template-columns: repeat(7, 1fr); gap: 4px; }
.dash-cal-cell {
  aspect-ratio: 1 / 0.82; border-radius: 8px; border: 1px solid #eef0f3;
  display: flex; flex-direction: column; align-items: center; justify-content: center;
  padding: 2px; position: relative;
}
.dash-cal-empty { border: none; }
.dash-cal-num { font-size: 11px; color: #616161; line-height: 1; }
.dash-cal-val {
  font-size: 8.5px; font-weight: 700; line-height: 1.1; margin-top: 2px; color: #f57c00;
  font-variant-numeric: tabular-nums; white-space: nowrap; letter-spacing: -0.2px;
  max-width: 100%; overflow: hidden; text-overflow: ellipsis;
}
.dash-cal-tem { background: #fff8e1; border-color: #ffe0b2; cursor: pointer; }
.dash-cal-vend { background: #e8f5e9; border-color: #c8e6c9; cursor: pointer; }
.dash-cal-val-v { color: #2e7d32; }
.dash-cal-sel-v { box-shadow: 0 0 0 2px #2e7d32 inset; }
.dash-cal-resumo { min-height: 28px; }
.dash-cal-venc { background: #ffebee; border-color: #ffcdd2; }
.dash-cal-venc .dash-cal-val { color: #e53935; }
.dash-cal-hoje { outline: 2px solid rgb(var(--v-theme-primary)); outline-offset: -2px; }
.dash-cal-hoje .dash-cal-num { font-weight: 800; color: rgb(var(--v-theme-primary)); }
.dash-cal-sel { box-shadow: 0 0 0 2px #e53935 inset; }

/* Indicadores do Ponto de Equilíbrio (grade 2x2) */
.pe-stat {
  background: #f6f4fb;
  border: 1px solid #ece7f5;
  border-radius: 10px;
  padding: 8px 10px;
  height: 100%;
}
.pe-stat-lbl { font-size: 0.7rem; color: #78909c; line-height: 1.1; }
.pe-stat-val { font-size: 1rem; font-weight: 700; margin-top: 2px; }
.pe-stat--ok { background: #edf7ee; border-color: #d7ecd9; }
.pe-stat--warn { background: #fff8e9; border-color: #f7e6c2; }
</style>
