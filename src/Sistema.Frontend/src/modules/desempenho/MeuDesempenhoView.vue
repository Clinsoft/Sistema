<template>
  <div>
    <!-- Portão: precisa aceitar o termo para acessar o painel -->
    <TermoAceiteAssinatura v-if="aceiteVerificado && !aceito" @assinado="onAssinado" />

    <div v-else-if="aceiteVerificado">
    <div class="d-flex align-center mb-4 flex-wrap ga-2">
      <div class="text-h6 font-weight-bold flex-grow-1">
        <v-icon class="mr-1" color="amber-darken-2">mdi-medal-outline</v-icon>Meu Desempenho
      </div>
      <v-select v-model.number="mes" label="Mês" :items="meses" item-title="label" item-value="value"
        variant="outlined" density="compact" hide-details style="max-width:150px" @update:model-value="carregar" />
      <v-text-field v-model.number="ano" label="Ano" type="number"
        variant="outlined" density="compact" hide-details style="max-width:104px" @change="carregar" />
    </div>

    <div v-if="d && !d.semDados">
      <!-- Valor do prêmio pela regra x quanto está valendo agora -->
      <v-card rounded="xl" elevation="2" class="pa-5 mb-4">
        <v-row>
          <v-col v-if="regra" cols="12" sm="6">
            <div class="text-caption font-weight-bold text-uppercase" style="letter-spacing:.08em">Valor do prêmio pela regra</div>
            <div class="text-h3 font-weight-bold text-amber-darken-4">R$ {{ fmt(regra.valorBase) }}</div>
            <div class="text-body-2 text-medium-emphasis mt-1">
              É o valor cheio: loja e meta individual em {{ metaCheia }}% ou mais e 100 pontos de performance.
            </div>
          </v-col>
          <v-col cols="12" :sm="regra ? 6 : 12">
            <div class="text-caption font-weight-bold text-uppercase" style="letter-spacing:.08em">{{ mesAtual ? 'Com o resultado de hoje' : 'Resultado do mês' }}</div>
            <div class="text-h3 font-weight-bold" :class="d.premio > 0 ? 'text-success' : 'text-medium-emphasis'">R$ {{ fmt(d.premio) }}</div>
            <div v-if="motivoSemPremio" class="text-body-2 text-error mt-1">{{ motivoSemPremio }}</div>
            <v-btn class="mt-2" size="small" variant="tonal" color="red-darken-1" prepend-icon="mdi-file-pdf-box"
              :loading="baixando" @click="baixarDemonstrativo">Baixar demonstrativo</v-btn>
          </v-col>
        </v-row>
        <template v-if="regra">
          <v-divider class="my-3" />
          <div v-for="f in faixas" :key="f.t" class="d-flex justify-space-between text-body-2 py-1 ga-4">
            <span>{{ f.t }}</span><b class="text-no-wrap">{{ f.v }}</b>
          </div>
          <div class="text-caption text-medium-emphasis mt-1">Esses valores são multiplicados pela sua performance. Exemplo: com 80 pontos, você recebe 80%.</div>
        </template>
      </v-card>

      <!-- Falta lançada na escala: zera o prêmio do mês -->
      <v-alert v-if="d.faltas?.length" type="error" variant="tonal" class="mb-4" icon="mdi-calendar-remove">
        <div class="font-weight-bold">Falta registrada na escala: {{ d.faltas.map(fmtData).join(', ') }}</div>
        <div class="text-body-2">Pela regra da premiação, falta sem justificativa zera o prêmio do mês. Se você tem atestado, fale com a gestão.</div>
      </v-alert>

      <!-- Portões -->
      <v-row dense class="mb-2">
        <v-col cols="12" sm="4">
          <v-card rounded="lg" class="pa-4 h-100">
            <div class="text-caption font-weight-bold text-uppercase text-medium-emphasis mb-1">Minha meta de venda</div>
            <div class="text-h6">R$ {{ fmt(d.vendaIndividual) }}</div>
            <div class="text-caption text-medium-emphasis">de R$ {{ fmt(d.metaIndividual) }}</div>
            <v-progress-linear :model-value="Math.min(100, d.percentIndividual)" height="8" rounded class="mt-2"
              :color="d.percentIndividual >= metaCheia ? 'success' : d.percentIndividual >= metaMinima ? 'amber-darken-2' : 'error'" />
            <div class="text-caption mt-1" :class="corPct(d.percentIndividual)">{{ pct(d.percentIndividual) }}% da meta (mínimo para o prêmio: {{ metaMinima }}%)</div>
          </v-card>
        </v-col>
        <v-col cols="12" sm="4">
          <v-card rounded="lg" class="pa-4 h-100">
            <div class="text-caption font-weight-bold text-uppercase text-medium-emphasis mb-1">Minha loja</div>
            <div class="text-h6">R$ {{ fmt(d.faturamentoLoja) }}</div>
            <div class="text-caption text-medium-emphasis">de R$ {{ fmt(d.metaLoja) }}</div>
            <v-progress-linear :model-value="Math.min(100, d.percentLoja)" height="8" rounded class="mt-2"
              :color="d.percentLoja >= metaCheia ? 'success' : d.percentLoja >= metaMinima ? 'amber-darken-2' : 'error'" />
            <div class="text-caption mt-1" :class="corPct(d.percentLoja)">{{ pct(d.percentLoja) }}% da meta (mínimo para o prêmio: {{ metaMinima }}%)</div>
          </v-card>
        </v-col>
        <v-col cols="12" sm="4">
          <v-card rounded="lg" class="pa-4 h-100">
            <div class="text-caption font-weight-bold text-uppercase text-medium-emphasis mb-1">Performance comercial</div>
            <div class="text-h6">{{ pct(d.performancePercent) }}<span class="text-body-2"> pts</span></div>
            <div class="text-caption text-medium-emphasis">{{ d.semanasAvaliadas }} semana(s) avaliada(s)</div>
            <v-progress-linear :model-value="d.performancePercent" height="8" rounded class="mt-2" color="amber-darken-2" />
            <div v-if="d.descontoValidade > 0" class="text-caption mt-1 text-error">−{{ d.descontoValidade }} pts: produto vencido na loja</div>
            <div v-if="d.descontoAtendimentoWhatsapp > 0" class="text-caption mt-1 text-error" style="cursor:pointer;text-decoration:underline"
              @click="abrirConversasWhats" title="Ver quais conversas ficaram sem resposta">
              −{{ d.descontoAtendimentoWhatsapp }} pts: conversas do WhatsApp sem resposta em 6h
              <v-icon size="13" icon="mdi-open-in-new" />
            </div>
            <div v-if="d.descontoValidadeLancamento > 0" class="text-caption mt-1 text-error">−{{ d.descontoValidadeLancamento }} pts: validade/lote não lançado em 7 dias (NF-e da loja)</div>
            <div v-else class="text-caption mt-1 text-medium-emphasis">multiplica o valor base</div>
          </v-card>
        </v-col>
      </v-row>

      <!-- Projeção pelo ritmo: no ritmo atual, vai bater a meta? -->
      <v-card v-if="d.projecao" rounded="lg" class="pa-4 mb-3">
        <div class="d-flex align-center mb-2">
          <v-icon icon="mdi-speedometer" color="deep-purple" class="mr-2" />
          <span class="text-subtitle-1 font-weight-bold">No ritmo de hoje, você bate a meta?</span>
          <v-spacer />
          <span class="text-caption text-medium-emphasis">faltam {{ d.projecao.diasRestantes }} dia(s) no mês</span>
        </div>
        <v-row dense>
          <v-col v-for="p in [
              { t: 'Minha meta', x: d.projecao.individual },
              { t: 'Meta da loja', x: d.projecao.loja }
            ]" :key="p.t" cols="12" md="6">
            <v-card variant="tonal" :color="p.x.vaiBater ? 'success' : 'error'" rounded="lg" class="pa-3 h-100">
              <div class="d-flex align-center mb-1">
                <span class="text-caption font-weight-bold text-uppercase">{{ p.t }}</span>
                <v-spacer />
                <v-chip size="small" :color="p.x.vaiBater ? 'success' : 'error'" variant="flat">
                  <v-icon start size="14">{{ p.x.vaiBater ? 'mdi-check-bold' : 'mdi-alert' }}</v-icon>
                  {{ p.x.vaiBater ? 'No ritmo, bate!' : 'No ritmo, NÃO bate' }}
                </v-chip>
              </div>
              <div class="text-body-2">
                Projeção do mês: <b>R$ {{ fmt(p.x.projecao) }}</b>
                <span class="text-medium-emphasis"> ({{ p.x.percentProjecao ?? '—' }}% da meta de R$ {{ fmt(p.x.meta) }})</span>
              </div>
              <div class="text-caption text-medium-emphasis">
                Já feito: R$ {{ fmt(p.x.realizado) }} ({{ p.x.percentAtual ?? '—' }}%)
              </div>
              <v-divider class="my-2" />
              <div v-if="p.x.falta > 0" class="text-body-2">
                Falta <b>R$ {{ fmt(p.x.falta) }}</b> —
                venda <b>R$ {{ fmt(p.x.porDia) }}/dia</b> nos dias que restam.
              </div>
              <div v-else class="text-body-2 font-weight-bold" :class="p.x.vaiBater ? 'text-success' : ''">
                Meta já atingida! 🎉
              </div>
            </v-card>
          </v-col>
        </v-row>
      </v-card>

      <!-- Como o prêmio é formado -->
      <v-card rounded="lg" class="pa-4 mb-3">
        <div class="text-subtitle-2 font-weight-bold mb-2">Como seu prêmio é calculado</div>
        <div class="d-flex align-center flex-wrap ga-2 text-body-2">
          <v-chip variant="tonal" :color="d.baseLoja > 0 ? 'success' : 'grey'">Base loja: R$ {{ fmt(d.baseLoja) }}</v-chip>
          <span>×</span>
          <v-chip variant="tonal" :color="d.fatorIndividual > 0 ? 'success' : 'grey'">Fator individual: {{ (d.fatorIndividual * 100).toFixed(0) }}%</v-chip>
          <span>×</span>
          <v-chip variant="tonal" color="amber-darken-2">Performance: {{ pct(d.performancePercent) }}%</v-chip>
          <span>=</span>
          <v-chip variant="flat" :color="d.premio > 0 ? 'success' : 'grey'"><b>R$ {{ fmt(d.premio) }}</b></v-chip>
        </div>
        <div v-if="!d.elegivel || d.temCorte" class="mt-2">
          <v-alert type="warning" variant="tonal" density="compact">{{ d.motivo }}</v-alert>
        </div>
      </v-card>

      <!-- Semanas -->
      <v-card v-if="d.avaliacoes && d.avaliacoes.length" rounded="lg" class="pa-4">
        <div class="text-subtitle-2 font-weight-bold mb-2">Avaliações da semana</div>
        <div class="text-caption text-medium-emphasis mb-2">Clique na semana para ver a nota de cada item avaliado.</div>
        <v-expansion-panels variant="accordion" multiple>
          <v-expansion-panel v-for="a in d.avaliacoes" :key="a.inicioSemana">
            <v-expansion-panel-title>
              <div class="d-flex align-center ga-2 flex-wrap">
                <v-icon size="18" :color="a.pontos >= 70 ? 'success' : 'amber-darken-2'">mdi-clipboard-check-outline</v-icon>
                <span class="font-weight-medium">Semana de {{ fmtData(a.inicioSemana) }}</span>
                <v-chip size="small" variant="flat" :color="a.pontos >= 70 ? 'success' : 'amber-darken-2'">{{ a.pontos }} / 100 pts</v-chip>
              </div>
            </v-expansion-panel-title>
            <v-expansion-panel-text>
              <div v-for="g in grupos(a)" :key="g.grupo" class="mb-3">
                <div class="text-caption font-weight-bold text-uppercase text-medium-emphasis mb-1">
                  {{ g.grupo }} <span class="text-medium-emphasis">· {{ g.subtotal }}/{{ g.max }} pts</span>
                </div>
                <div v-for="it in g.itens" :key="it.nome" class="d-flex align-center ga-2 py-1"
                  style="border-bottom:1px solid rgba(128,128,128,.12)">
                  <span class="text-body-2 flex-grow-1">{{ it.nome }}</span>
                  <v-chip size="x-small" variant="tonal" :color="corNivel(it.nivel)">{{ it.nivel }}</v-chip>
                  <span class="text-caption text-medium-emphasis" style="min-width:56px;text-align:right">{{ it.pts }} / {{ it.max }}</span>
                </div>
              </div>
              <div v-if="a.observacao" class="text-caption mt-2"><b>Observação:</b> {{ a.observacao }}</div>
            </v-expansion-panel-text>
          </v-expansion-panel>
        </v-expansion-panels>
      </v-card>
    </div>

    <v-alert v-else type="info" variant="tonal">Ainda não há dados de desempenho para você neste período.</v-alert>
    </div>

    <!-- Conversas que estouraram o SLA de 6h -->
    <v-dialog v-model="dialogWhats" max-width="620">
      <v-card rounded="xl">
        <v-card-title class="pa-4 d-flex align-center">
          <v-icon icon="mdi-whatsapp" color="green" class="mr-2" />
          <span>Conversas sem resposta em 6h</span>
          <v-spacer />
          <v-btn icon="mdi-close" variant="text" @click="dialogWhats = false" />
        </v-card-title>
        <v-divider />
        <v-card-text class="pa-4">
          <div v-if="carregandoWhats" class="text-center py-6">
            <v-progress-circular indeterminate color="green" />
          </div>
          <template v-else>
            <div class="text-caption text-medium-emphasis mb-3">
              Cada conversa abaixo ficou sem resposta por mais de 6h de horário de funcionamento e
              descontou <b>{{ whatsPontosPorOcorrencia }} pts</b> da performance. O desconto é da <b>loja</b>
              (vale para todas as atendentes), não individual.
            </div>
            <v-table v-if="conversasWhats.length" density="compact">
              <thead><tr>
                <th>Quando</th><th>Contato</th><th>Mensagem sem resposta</th>
              </tr></thead>
              <tbody>
                <tr v-for="(c, i) in conversasWhats" :key="i">
                  <td class="text-no-wrap">{{ fmtDataHora(c.data) }}</td>
                  <td class="text-no-wrap">
                    {{ c.contato || telFormatado(c.telefone) }}
                    <div v-if="c.contato" class="text-caption text-medium-emphasis">{{ telFormatado(c.telefone) }}</div>
                  </td>
                  <td class="text-body-2">
                    <span v-if="c.mensagem">{{ c.mensagem }}</span>
                    <i v-else class="text-medium-emphasis">({{ rotuloTipo(c.tipo) }})</i>
                  </td>
                </tr>
              </tbody>
            </v-table>
            <v-alert v-else type="success" variant="tonal">Nenhuma conversa sem resposta neste mês. 🎉</v-alert>
          </template>
        </v-card-text>
      </v-card>
    </v-dialog>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import { useRoute } from 'vue-router'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import TermoAceiteAssinatura from './TermoAceiteAssinatura.vue'

const auth = useAuthStore()
const route = useRoute()
// Abre no mês/ano da URL (ex.: vindo do aviso de premiação no sininho); senão, mês atual.
const qMes = Number(route.query.mes), qAno = Number(route.query.ano)
const mes = ref(qMes >= 1 && qMes <= 12 ? qMes : new Date().getMonth() + 1)
const ano = ref(qAno >= 2000 ? qAno : new Date().getFullYear())
const d = ref<any>(null)
const aceiteVerificado = ref(false)
const aceito = ref(false)
const meses = [
  { value: 1, label: 'Janeiro' }, { value: 2, label: 'Fevereiro' }, { value: 3, label: 'Março' },
  { value: 4, label: 'Abril' }, { value: 5, label: 'Maio' }, { value: 6, label: 'Junho' },
  { value: 7, label: 'Julho' }, { value: 8, label: 'Agosto' }, { value: 9, label: 'Setembro' },
  { value: 10, label: 'Outubro' }, { value: 11, label: 'Novembro' }, { value: 12, label: 'Dezembro' },
]
const fmt = (v: number) => (v ?? 0).toLocaleString('pt-BR', { minimumFractionDigits: 2 })
const pct = (v: number) => (v ?? 0).toFixed(1)
// De janeiro/2027 em diante o prêmio exige 103% (sem faixa reduzida); antes, 90% com proporcional até 100%.
const metaMinima = computed(() => ano.value >= 2027 ? 103 : 90)
const metaCheia = computed(() => ano.value >= 2027 ? 103 : 100)
const corPct = (v: number) => v >= metaCheia.value ? 'text-success' : v >= metaMinima.value ? 'text-amber-darken-2' : 'text-error'
const fmtData = (s: string) => new Date(s + 'T12:00:00').toLocaleDateString('pt-BR')
const corNivel = (n: string) => n === 'Consistente' ? 'success' : n === 'Parcial' ? 'amber-darken-2' : 'grey'
function grupos(a: any) {
  const m: Record<string, any[]> = {}
  for (const it of (a?.itens ?? [])) { (m[it.grupo] ||= []).push(it) }
  return Object.entries(m).map(([grupo, itens]) => ({
    grupo, itens,
    subtotal: (itens as any[]).reduce((s, x) => s + Number(x.pts || 0), 0),
    max: (itens as any[]).reduce((s, x) => s + Number(x.max || 0), 0),
  }))
}
const fmtDataHora = (s: string) => new Date(s).toLocaleString('pt-BR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' })
const telFormatado = (t: string) => {
  const d2 = (t || '').replace(/\D/g, '')
  const n = d2.startsWith('55') ? d2.slice(2) : d2
  if (n.length === 11) return `(${n.slice(0,2)}) ${n.slice(2,7)}-${n.slice(7)}`
  if (n.length === 10) return `(${n.slice(0,2)}) ${n.slice(2,6)}-${n.slice(6)}`
  return t
}
const rotuloTipo = (t: string) => ({ audio: 'áudio', image: 'imagem', video: 'vídeo', document: 'documento' } as any)[t] || 'mensagem'

const dialogWhats = ref(false)
const carregandoWhats = ref(false)
const conversasWhats = ref<any[]>([])
const whatsPontosPorOcorrencia = ref(10)
async function abrirConversasWhats() {
  dialogWhats.value = true
  carregandoWhats.value = true
  try {
    const r = await api.get('/premiacao/minhas-penalidades-whatsapp', { params: { empresaId: auth.empresaId, ano: ano.value, mes: mes.value } })
    conversasWhats.value = r.data?.itens ?? []
  } catch { conversasWhats.value = [] }
  finally { carregandoWhats.value = false }
}

// Valor da regra (metas e valor base da loja no mês), o mesmo que aparece no regulamento.
const regra = ref<any>(null)
const mesAtual = computed(() => ano.value === new Date().getFullYear() && mes.value === new Date().getMonth() + 1)
const motivoSemPremio = computed(() => {
  if (!d.value || d.value.premio > 0) return ''
  if (d.value.motivo) return d.value.motivo
  return d.value.semanasAvaliadas ? 'Performance zerada pelos descontos' : 'Avaliação do mês ainda não lançada'
})
const faixas = computed(() => {
  const cheio = `R$ ${fmt(regra.value?.valorBase)}`
  if (ano.value >= 2027) return [
    { t: 'Loja e meta individual em 103% ou mais', v: cheio },
    { t: 'Loja ou meta individual abaixo de 103%', v: 'sem prêmio' },
  ]
  return [
    { t: 'Loja em 100% ou mais da meta', v: cheio },
    { t: 'Loja entre 90% e 99% da meta', v: `R$ ${fmt(regra.value?.valorBaseReduzido)}` },
    { t: 'Meta individual entre 90% e 99%', v: 'proporcional' },
    { t: 'Loja ou meta individual abaixo de 90%', v: 'sem prêmio' },
  ]
})

async function carregar() {
  const rg = await api.get('/premiacao/regulamento', { params: { empresaId: auth.empresaId, ano: ano.value, mes: mes.value } }).catch(() => null)
  regra.value = rg?.data?.valorBase > 0 ? rg!.data : null
  const r = await api.get('/premiacao/meu-desempenho', { params: { empresaId: auth.empresaId, ano: ano.value, mes: mes.value } }).catch(() => ({ data: { semDados: true } }))
  d.value = r.data
}
async function verificarAceite() {
  try {
    const r = await api.get('/premiacao/meu-aceite', { params: { empresaId: auth.empresaId } })
    aceito.value = !!r.data.aceito
  } catch { aceito.value = false }
  aceiteVerificado.value = true
  if (aceito.value) await carregar()
}
async function onAssinado() { aceito.value = true; await carregar() }

const baixando = ref(false)
async function baixarDemonstrativo() {
  if (!d.value?.colaboradorId) return
  baixando.value = true
  try {
    const r = await api.get('/premiacao/demonstrativo-pdf', {
      params: { empresaId: auth.empresaId, ano: ano.value, mes: mes.value, colaboradorId: d.value.colaboradorId }, responseType: 'blob',
    })
    const url = URL.createObjectURL(r.data as Blob)
    const link = document.createElement('a')
    link.href = url; link.download = `meu-premio-${ano.value}-${String(mes.value).padStart(2, '0')}.pdf`; link.click()
    setTimeout(() => URL.revokeObjectURL(url), 60000)
  } finally { baixando.value = false }
}
onMounted(verificarAceite)
</script>
