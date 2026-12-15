<template>
  <div class="pa-4" style="max-width: 900px">
    <div class="text-h5 font-weight-bold">Meu RH</div>
    <div class="text-caption text-medium-emphasis mb-3">Seus holerites, comunicados da empresa e pedido de férias</div>

    <v-tabs v-model="aba" color="primary" class="mb-4">
      <v-tab value="holerites" prepend-icon="mdi-file-document-outline">Holerites <v-badge v-if="holPend" :content="holPend" color="error" inline /></v-tab>
      <v-tab value="comunicados" prepend-icon="mdi-bullhorn-outline">Comunicados <v-badge v-if="comPend" :content="comPend" color="error" inline /></v-tab>
      <v-tab value="ferias" prepend-icon="mdi-beach">Férias</v-tab>
    </v-tabs>

    <template v-if="aba === 'holerites'">
      <v-list v-if="dados?.holerites?.length" lines="two">
        <v-list-item v-for="h in dados.holerites" :key="h.id" prepend-icon="mdi-file-pdf-box">
          <v-list-item-title>{{ String(h.mes).padStart(2, '0') }}/{{ h.ano }} — {{ h.tipo }}</v-list-item-title>
          <v-list-item-subtitle>{{ h.cienteEm ? `Recebimento confirmado em ${h.cienteEm}` : 'Abra e confirme o recebimento' }}</v-list-item-subtitle>
          <template #append>
            <v-btn size="small" variant="tonal" class="mr-2" @click="abrir(h)">Abrir</v-btn>
            <v-btn v-if="!h.cienteEm" size="small" color="primary" variant="flat" @click="ciente(h)">Confirmo que recebi</v-btn>
          </template>
        </v-list-item>
      </v-list>
      <div v-else class="text-medium-emphasis pa-4">Nenhum holerite disponível ainda.</div>
    </template>

    <template v-if="aba === 'comunicados'">
      <v-card v-for="c in dados?.comunicados ?? []" :key="c.id" variant="outlined" class="mb-3">
        <v-card-title class="text-subtitle-1">{{ c.titulo }}</v-card-title>
        <v-card-subtitle>{{ c.criadoEm }}{{ c.criadoPor ? ` · ${c.criadoPor}` : '' }}</v-card-subtitle>
        <v-card-text style="white-space: pre-wrap">{{ c.texto }}</v-card-text>
        <v-card-actions>
          <span v-if="c.lidoEm" class="text-success text-body-2 ml-2">✔ Ciente em {{ c.lidoEm }}</span>
          <v-btn v-else color="primary" variant="flat" @click="cienteCom(c)">Li e estou ciente</v-btn>
        </v-card-actions>
      </v-card>
      <div v-if="!dados?.comunicados?.length" class="text-medium-emphasis pa-4">Nenhum comunicado.</div>
    </template>

    <template v-if="aba === 'ferias'">
      <v-card variant="outlined" class="mb-3">
        <v-card-title class="text-subtitle-1">Meu saldo</v-card-title>
        <v-table density="compact">
          <thead><tr><th>Período aquisitivo</th><th>Saldo</th><th>Tirar até</th></tr></thead>
          <tbody>
            <tr v-for="p in dados?.periodos ?? []" :key="p.inicio">
              <td>{{ fmtD(p.inicio) }} a {{ fmtD(p.fim) }} <span v-if="!p.completo" class="text-caption text-medium-emphasis">(em andamento)</span></td>
              <td>{{ p.saldo }} dia(s)</td><td>{{ p.completo ? fmtD(p.limite) : '—' }}</td>
            </tr>
          </tbody>
        </v-table>
        <div v-if="dados?.ferias?.length" class="pa-3 text-body-2"><b>Férias marcadas:</b>
          <span v-for="f in dados.ferias" :key="f.inicio" class="ml-2">{{ fmtD(f.inicio) }} a {{ fmtD(f.fim) }}</span></div>
      </v-card>

      <v-card variant="outlined" class="mb-3 pa-3">
        <div class="font-weight-bold mb-2">Pedir férias</div>
        <div class="d-flex flex-wrap ga-2">
          <v-text-field v-model="ped.inicio" type="date" label="Começar em" density="compact" style="max-width: 180px" :min="minInicio" />
          <v-select v-model="ped.dias" :items="[5, 10, 14, 15, 20, 30]" label="Dias de descanso" density="compact" style="max-width: 160px" />
          <v-select v-model="ped.abono" :items="[0, 5, 10]" label="Vender dias" density="compact" style="max-width: 140px" />
        </div>
        <v-text-field v-model="ped.observacao" label="Observação (opcional)" density="compact" />
        <div class="text-caption text-medium-emphasis mb-2">
          Peça com pelo menos 30 dias de antecedência. Não pode começar na sexta, no sábado nem nos 2 dias antes de feriado.
          Pode dividir em até 3 períodos (um deles com 14 dias ou mais). A gestão aprova ou recusa por aqui.
        </div>
        <v-btn color="primary" variant="flat" :loading="pedindo" @click="pedir">Enviar pedido</v-btn>
      </v-card>

      <v-table v-if="dados?.pedidos?.length" density="compact">
        <thead><tr><th>Pedido</th><th>Status</th><th></th></tr></thead>
        <tbody>
          <tr v-for="p in dados.pedidos" :key="p.id">
            <td>{{ fmtD(p.inicio) }} a {{ fmtD(p.fim) }} ({{ p.dias }}d{{ p.abono ? ` + vende ${p.abono}` : '' }})</td>
            <td><v-chip size="small" variant="tonal" :color="{ Pendente: 'orange', Aprovado: 'success', Recusado: 'error' }[p.status as string] ?? 'grey'">{{ p.status }}</v-chip>
              <span v-if="p.resposta" class="text-caption ml-2">{{ p.resposta }}</span></td>
            <td><v-btn v-if="p.status === 'Pendente'" size="small" variant="text" @click="cancelar(p)">Cancelar</v-btn></td>
          </tr>
        </tbody>
      </v-table>
    </template>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import { useRoute } from 'vue-router'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'

const auth = useAuthStore()
const notif = useNotifStore()
const route = useRoute()
const aba = ref(String(route.query.aba ?? 'holerites'))
const dados = ref<any>(null)
const ped = ref<any>({ inicio: '', dias: 30, abono: 0, observacao: '' })
const pedindo = ref(false)
const fmtD = (s: string) => s ? s.slice(0, 10).split('-').reverse().join('/') : ''
const holPend = computed(() => dados.value?.holerites?.filter((h: any) => !h.cienteEm).length ?? 0)
const comPend = computed(() => dados.value?.comunicados?.filter((c: any) => !c.lidoEm).length ?? 0)
const minInicio = computed(() => { const d = new Date(); d.setDate(d.getDate() + 30); return d.toISOString().slice(0, 10) })
const erro = (e: any, m: string) => notif.erro(e?.response?.data?.mensagem ?? m)

async function carregar() {
  try { dados.value = (await api.get('/meu-rh', { params: { empresaId: auth.empresaId } })).data } catch (e) { erro(e, 'Erro ao carregar.') }
}
async function abrir(h: any) {
  const r = await api.get(`/meu-rh/holerites/${h.id}/arquivo`, { responseType: 'blob' })
  window.open(URL.createObjectURL(r.data), '_blank')
}
async function ciente(h: any) {
  if (!confirm('Confirma que recebeu e conferiu este holerite?')) return
  try { await api.post(`/meu-rh/holerites/${h.id}/ciente`); await carregar() } catch (e) { erro(e, 'Erro.') }
}
async function cienteCom(c: any) {
  try { await api.post(`/meu-rh/comunicados/${c.id}/ciente`); await carregar() } catch (e) { erro(e, 'Erro.') }
}
async function pedir() {
  if (!ped.value.inicio) { notif.erro('Escolha a data de início.'); return }
  pedindo.value = true
  try { await api.post('/meu-rh/ferias', { empresaId: auth.empresaId, ...ped.value }); notif.ok('Pedido enviado! A gestão vai responder por aqui.'); ped.value = { inicio: '', dias: 30, abono: 0, observacao: '' }; await carregar() }
  catch (e) { erro(e, 'Erro ao pedir.') } finally { pedindo.value = false }
}
async function cancelar(p: any) {
  if (!confirm('Cancelar este pedido?')) return
  try { await api.delete(`/meu-rh/ferias/${p.id}`); await carregar() } catch (e) { erro(e, 'Erro.') }
}
onMounted(carregar)
</script>
