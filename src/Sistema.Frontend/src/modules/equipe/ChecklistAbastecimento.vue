<template>
  <div>
    <v-expansion-panels class="mb-3" :model-value="orientAberta" @update:model-value="salvarOrient">
      <v-expansion-panel value="o" elevation="0" class="orient">
        <v-expansion-panel-title class="py-2">
          <v-icon icon="mdi-information-outline" color="teal" class="mr-2" size="18" />
          <b class="text-body-2">Como funciona o abastecimento (leia antes)</b>
        </v-expansion-panel-title>
        <v-expansion-panel-text class="text-body-2">
          <p class="mb-2"><b>Por que existe:</b> colaboradoras observaram que no estoque havia produtos ficando abertos e desorganizados, e não havia como identificar de quem era a responsabilidade. A escala de reposição deixa claras as obrigações de cada uma, sem ninguém ser cobrada pelo que não fez.</p>
          <p class="mb-2"><b>Você não abastece sozinha.</b> A reposição faz parte das atividades de todas as atendentes. A escala só define <b>de quem é a vez</b> de cuidar dela na semana e de marcar o checklist — não há chefia nem comando sobre as colegas, todas têm a mesma função. As colegas do turno se ajudam sempre que preciso: a colaboração de todas é o que faz o trabalho acontecer. Na semana seguinte é a vez de outra, e você ajuda do mesmo jeito.</p>
          <p class="mb-1"><b>Horários (quem está na vez abre às 8h):</b></p>
          <ul class="mb-2 ml-5">
            <li><b>8h–9h</b> · Abertura, antes do movimento</li>
            <li><b>10h–12h</b> · Reposição do granel e dos embalados (a colega das 10h ajuda)</li>
            <li><b>14h–15h30</b> · Validade e estoque</li>
            <li><b>até 17h30</b> · Fechamento da reposição: estoque organizado e <b>todos os pacotes abertos bem fechados</b></li>
            <li>Na folga de quem está na vez, quem abrir faz a abertura; quem está na vez confere no dia seguinte</li>
          </ul>
          <p class="mb-0">Marque cada item abaixo ao longo do dia. Dúvidas, fale com a gestão. 💚</p>
        </v-expansion-panel-text>
      </v-expansion-panel>
    </v-expansion-panels>
    <div class="d-flex flex-wrap ga-1 mb-2">
      <v-chip v-for="d in diasSem" :key="d.iso" size="small" :variant="d.iso === sel ? 'flat' : 'outlined'"
        :color="corDia(d.iso)" @click="sel = d.iso">
        {{ d.rot }} · {{ qtd(d.iso) }}/{{ itens.length }}
      </v-chip>
    </div>
    <div class="d-flex align-center mb-1 text-caption">
      <span>{{ sel === hojeIso ? 'Hoje' : rotSel }}: {{ marcados.length }}/{{ itens.length }} feitos</span>
      <span v-if="info" class="ml-2 text-medium-emphasis">· marcado por {{ info.usuario ?? '—' }} às {{ hora(info.quando) }}</span>
      <v-spacer />
      <span v-if="!podeEditar" class="text-medium-emphasis">só leitura</span>
      <v-progress-circular v-if="salvando" size="14" width="2" indeterminate class="ml-2" />
    </div>
    <div v-for="g in grupos" :key="g.titulo" class="mb-2">
      <div class="text-caption font-weight-bold text-uppercase mt-1">{{ g.titulo }}</div>
      <v-checkbox v-for="i in g.itens" :key="i" v-model="marcados" :value="i" :label="i" :disabled="!podeEditar"
        density="compact" hide-details color="teal" class="ck" @update:model-value="agendarSalvar" />
    </div>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, watch, onMounted } from 'vue'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'

const props = defineProps<{ lojaId: string | null; inicioSemana: string }>()
const auth = useAuthStore()
const notif = useNotifStore()
// Orientação aberta na 1ª vez; depois lembra a escolha (por navegador)
const ORIENT_KEY = 'checklistOrientFechada'
const orientAberta = ref<string | undefined>((() => { try { return localStorage.getItem(ORIENT_KEY) ? undefined : 'o' } catch { return 'o' } })())
function salvarOrient(v: any) {
  orientAberta.value = v ?? undefined
  try { v ? localStorage.removeItem(ORIENT_KEY) : localStorage.setItem(ORIENT_KEY, '1') } catch { /* sem storage */ }
}
const ehGestor = computed(() => ['Administrador', 'Gerente'].includes(auth.usuario?.role ?? ''))

// Rotina de abastecimento e reposição (Manual de Operação EcoGranel — Abastecimento e FEFO).
const grupos = [
  { titulo: 'Abertura (antes do movimento)', itens: [
    'Percorrer a loja e anotar potes de granel abaixo de 1/3',
    'Conferir gôndolas e geladeira: falta de produto ou buraco na prateleira',
  ] },
  { titulo: 'Granel (potes de acrílico)', itens: [
    'Reabastecer os potes baixos com o produto do estoque',
    'FEFO: validade mais próxima sai primeiro — nunca misturar lote novo por baixo do antigo',
    'Pote limpo e seco antes de completar; sempre tampado no final',
    'Conferir a etiqueta do pote (nome e preço) e se está bem visível',
  ] },
  { titulo: 'Embalados', itens: [
    'Repor gôndolas e alinhar a frente dos produtos (rótulo virado para o cliente)',
    'Mais antigo na frente, mais novo atrás (FEFO)',
    'Conferir etiqueta de preço da gôndola em cada produto reposto',
  ] },
  { titulo: 'Validade e estoque', itens: [
    'Separar produtos vencendo nos próximos 30 dias e avisar a gestão (oferta)',
    'Retirar vencidos/avariados e lançar a perda no sistema',
    'Fazer a requisição de compra do que acabou ou está acabando no estoque',
  ] },
  { titulo: 'Fechamento da reposição', itens: [
    'Organizar o estoque/depósito e descartar caixas vazias',
    'Limpar respingos e farelos da área abastecida',
  ] },
]
const itens = grupos.flatMap(g => g.itens)

const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
const hojeIso = iso(new Date())
const SEM = ['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb']
const diasSem = computed(() => Array.from({ length: 7 }, (_, i) => {
  const [y, m, d] = props.inicioSemana.split('-').map(Number); const x = new Date(y, m - 1, d + i)
  return { iso: iso(x), rot: `${SEM[i]} ${String(x.getDate()).padStart(2, '0')}` }
}))
const sel = ref(hojeIso)
const rotSel = computed(() => diasSem.value.find(d => d.iso === sel.value)?.rot ?? sel.value)
const podeEditar = computed(() => !!props.lojaId && (ehGestor.value || sel.value === hojeIso))

type Reg = { data: string; itens: string[]; usuario: string | null; quando: string }
const regs = ref<Reg[]>([])
const info = computed(() => regs.value.find(r => r.data === sel.value))
const marcados = ref<string[]>([])
const qtd = (d: string) => (regs.value.find(r => r.data === d)?.itens ?? []).filter(i => itens.includes(i)).length
const corDia = (d: string) => { const q = qtd(d); return q === itens.length ? 'green' : q > 0 ? 'amber-darken-2' : d === hojeIso ? 'teal' : undefined }
const hora = (s: string) => new Date(s).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })

async function carregar() {
  if (!props.lojaId) return
  try {
    const r = await api.get('/escala/checklist', { params: { empresaId: auth.empresaId, localEstoqueId: props.lojaId,
      inicio: diasSem.value[0].iso, fim: diasSem.value[6].iso } })
    regs.value = r.data
  } catch { regs.value = [] }
  marcados.value = [...(info.value?.itens ?? [])]
}

const salvando = ref(false)
let timer: ReturnType<typeof setTimeout> | undefined
function agendarSalvar() { clearTimeout(timer); timer = setTimeout(salvar, 600) }
async function salvar() {
  if (!podeEditar.value) return
  salvando.value = true
  const data = sel.value
  try {
    await api.put('/escala/checklist', { empresaId: auth.empresaId, localEstoqueId: props.lojaId,
      data, tarefa: 'Abastecimento', itens: marcados.value })
    const nome = auth.usuario?.nome ?? null
    const r = regs.value.find(x => x.data === data)
    if (r) { r.itens = [...marcados.value]; r.usuario = nome; r.quando = new Date().toISOString() }
    else regs.value.push({ data, itens: [...marcados.value], usuario: nome, quando: new Date().toISOString() })
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao salvar o checklist.') }
  finally { salvando.value = false }
}

watch(sel, () => { marcados.value = [...(info.value?.itens ?? [])] })
watch(() => [props.lojaId, props.inicioSemana], () => {
  sel.value = diasSem.value.some(d => d.iso === hojeIso) ? hojeIso : diasSem.value[1].iso
  carregar()
})
onMounted(() => {
  if (!diasSem.value.some(d => d.iso === hojeIso)) sel.value = diasSem.value[1].iso
  carregar()
})
</script>

<style scoped>
.ck :deep(.v-label) { font-size: 13px; opacity: 1; }
.orient { border: 1px solid rgba(0,128,128,.3); background: rgba(0,128,128,.05); }
</style>
