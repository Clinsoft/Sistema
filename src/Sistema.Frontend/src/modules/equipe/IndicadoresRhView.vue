<template>
  <div class="pa-4">
    <div class="d-flex flex-wrap align-center ga-3 mb-3">
      <div>
        <div class="text-h5 font-weight-bold">Indicadores de RH</div>
        <div class="text-caption text-medium-emphasis">Últimos 12 meses · quadro, rotatividade, absenteísmo e custo de pessoal sobre o faturamento</div>
      </div>
      <v-spacer />
      <v-select v-model="loja" :items="[{ id: null, nome: 'Todas as lojas' }, ...(dados?.lojas ?? [])]" item-title="nome" item-value="id"
        label="Loja" density="compact" hide-details style="max-width: 240px" @update:model-value="carregar" />
    </div>
    <v-progress-linear v-if="carregando" indeterminate class="mb-2" />

    <v-row v-if="atual" dense class="mb-3">
      <v-col cols="6" md="3"><v-card variant="tonal" class="pa-3"><div class="text-caption">Quadro atual</div><div class="text-h5">{{ atual.quadro }}</div></v-card></v-col>
      <v-col cols="6" md="3"><v-card variant="tonal" class="pa-3" :color="media('absenteismo') > 3 ? 'orange' : undefined">
        <div class="text-caption">Absenteísmo médio (12m)</div><div class="text-h5">{{ media('absenteismo').toFixed(1) }}%</div>
        <div class="text-caption">referência no varejo: até ~3%</div></v-card></v-col>
      <v-col cols="6" md="3"><v-card variant="tonal" class="pa-3"><div class="text-caption">Rotatividade média/mês</div><div class="text-h5">{{ media('rotatividade').toFixed(1) }}%</div></v-card></v-col>
      <v-col cols="6" md="3"><v-card variant="tonal" class="pa-3" :color="(mediaCusto ?? 0) > 15 ? 'orange' : undefined">
        <div class="text-caption">Custo de pessoal / faturamento</div><div class="text-h5">{{ mediaCusto == null ? '—' : mediaCusto.toFixed(1) + '%' }}</div>
        <div class="text-caption">média dos meses com venda</div></v-card></v-col>
    </v-row>

    <v-card variant="outlined" class="mb-3">
      <v-table density="compact">
        <thead><tr><th>Mês</th><th class="text-center">Quadro</th><th class="text-center">Admissões</th><th class="text-center">Desligamentos</th><th class="text-right">Rotatividade</th>
          <th class="text-center">Faltas</th><th class="text-center">Atestados</th><th class="text-right">Absenteísmo</th><th class="text-right">Custo pessoal*</th><th class="text-right">Faturamento</th><th class="text-right">Custo/fat.</th></tr></thead>
        <tbody>
          <tr v-for="m in [...(dados?.meses ?? [])].reverse()" :key="m.mes">
            <td>{{ m.mes.split('-').reverse().join('/') }}</td><td class="text-center">{{ m.quadro }}</td><td class="text-center">{{ m.admissoes || '—' }}</td>
            <td class="text-center">{{ m.desligamentos || '—' }}</td><td class="text-right">{{ m.rotatividade }}%</td>
            <td class="text-center">{{ m.faltas || '—' }}</td><td class="text-center">{{ m.atestados || '—' }}</td>
            <td class="text-right" :class="m.absenteismo > 3 ? 'text-orange font-weight-bold' : ''">{{ m.diasPrevistos ? m.absenteismo + '%' : '—' }}</td>
            <td class="text-right">{{ brl(m.custoPessoal) }}</td><td class="text-right">{{ m.faturamento ? brl(m.faturamento) : '—' }}</td>
            <td class="text-right">{{ m.custoSobreFaturamento != null ? m.custoSobreFaturamento + '%' : '—' }}</td>
          </tr>
        </tbody>
      </v-table>
      <div class="text-caption text-medium-emphasis pa-2">
        * Custo estimado = salários + FGTS 8% + provisão de 13º e férias + 1/3 (sem horas extras/benefícios). Absenteísmo = (faltas + atestados) ÷ dias escalados — só conta meses com escala lançada.
        Rotatividade = média de admissões e desligamentos ÷ quadro.
      </div>
    </v-card>

    <v-card variant="outlined">
      <v-card-title class="text-subtitle-1">Quem mais faltou nos últimos 90 dias</v-card-title>
      <v-table density="compact">
        <thead><tr><th>Colaboradora</th><th class="text-center">Faltas</th><th class="text-center">Atestados</th></tr></thead>
        <tbody>
          <tr v-for="r in dados?.ranking ?? []" :key="r.nome"><td>{{ r.nome }}</td><td class="text-center">{{ r.faltas }}</td><td class="text-center">{{ r.atestados }}</td></tr>
          <tr v-if="!dados?.ranking?.length"><td colspan="3" class="text-center text-medium-emphasis">Nenhuma falta ou atestado no período.</td></tr>
        </tbody>
      </v-table>
    </v-card>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'

const auth = useAuthStore()
const notif = useNotifStore()
const dados = ref<any>(null)
const loja = ref<string | null>(null)
const carregando = ref(false)
const brl = (v: number) => (v ?? 0).toLocaleString('pt-BR', { style: 'currency', currency: 'BRL', maximumFractionDigits: 0 })
const atual = computed(() => dados.value?.meses?.at(-1))
function media(campo: string) {
  const ms = (dados.value?.meses ?? []).filter((m: any) => campo !== 'absenteismo' || m.diasPrevistos > 0)
  return ms.length ? ms.reduce((s: number, m: any) => s + Number(m[campo] ?? 0), 0) / ms.length : 0
}
const mediaCusto = computed(() => {
  const ms = (dados.value?.meses ?? []).filter((m: any) => m.custoSobreFaturamento != null)
  return ms.length ? ms.reduce((s: number, m: any) => s + m.custoSobreFaturamento, 0) / ms.length : null
})
async function carregar() {
  carregando.value = true
  try { dados.value = (await api.get('/rh-extra/indicadores', { params: { empresaId: auth.empresaId, localEstoqueId: loja.value } })).data }
  catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao carregar.') } finally { carregando.value = false }
}
onMounted(carregar)
</script>
