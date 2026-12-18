<template>
  <div class="pa-4">
    <div class="text-h5 font-weight-bold">Holerites, Comunicados e Férias</div>
    <div class="text-caption text-medium-emphasis mb-3">Tudo com registro de ciência da colaboradora (data, hora e IP) — vale como prova</div>
    <v-tabs v-model="aba" color="primary" class="mb-4">
      <v-tab value="holerites" prepend-icon="mdi-file-document-outline">Holerites</v-tab>
      <v-tab value="comunicados" prepend-icon="mdi-bullhorn-outline">Comunicados</v-tab>
      <v-tab value="ferias" prepend-icon="mdi-beach">Pedidos de férias <v-badge v-if="pendFerias" :content="pendFerias" color="error" inline /></v-tab>
    </v-tabs>

    <!-- ═══ HOLERITES ═══ -->
    <template v-if="aba === 'holerites'">
      <v-card variant="outlined" class="mb-3 pa-3">
        <div class="d-flex flex-wrap align-center ga-2">
          <div>
            <div class="font-weight-bold">PDF único com todas as funcionárias</div>
            <div class="text-caption text-medium-emphasis">O sistema separa por pessoa, publica no "Meu RH" de cada uma e acerta o valor em Contas a Pagar. Você confere antes.</div>
          </div>
          <v-spacer />
          <v-btn color="primary" variant="flat" prepend-icon="mdi-file-document-multiple-outline" @click="lote?.abrir()">Enviar PDF de todas</v-btn>
        </div>
      </v-card>
      <HoleriteLoteDialog ref="lote" @publicado="c => { mesHol = c; carregarHolerites() }" />
      <v-card variant="outlined" class="mb-3 pa-3">
        <div class="font-weight-bold mb-2">Enviar holerite de uma pessoa só</div>
        <div class="d-flex flex-wrap ga-2 align-center">
          <v-select v-model="hol.usuarioId" :items="colaboradores" item-title="nome" item-value="id" label="Colaboradora" density="compact" hide-details style="min-width: 220px" />
          <v-select v-model="hol.tipo" :items="tiposHol" label="Tipo" density="compact" hide-details style="max-width: 190px" />
          <v-file-input v-model="hol.arquivo" accept=".pdf" label="PDF" density="compact" hide-details prepend-icon="mdi-paperclip" style="min-width: 220px" />
          <v-btn color="primary" variant="flat" :loading="enviandoHol" @click="enviarHolerite">Enviar</v-btn>
        </div>
        <div class="text-caption text-medium-emphasis mt-1">Competência: {{ mesHol.split('-').reverse().join('/') }} (mude no filtro abaixo). Ela vê em "Meu RH" e confirma o recebimento.</div>
      </v-card>
      <div class="d-flex align-center ga-3 mb-2">
        <v-text-field v-model="mesHol" type="month" label="Competência" density="compact" hide-details style="max-width: 180px" @update:model-value="carregarHolerites" />
        <span class="text-body-2">{{ holerites.filter(h => h.cienteEm).length }}/{{ holerites.length }} com ciência</span>
      </div>
      <v-table density="compact">
        <thead><tr><th>Colaboradora</th><th>Tipo</th><th>Arquivo</th><th>Enviado</th><th>Ciência</th><th></th></tr></thead>
        <tbody>
          <tr v-for="h in holerites" :key="h.id">
            <td>{{ h.nome }}</td><td>{{ h.tipo }}</td>
            <td><a href="#" @click.prevent="abrirHolerite(h)">{{ h.arquivoNome }}</a></td>
            <td class="text-caption">{{ h.enviadoEm }}</td>
            <td><v-chip v-if="h.cienteEm" color="success" size="small" variant="tonal">✔ {{ h.cienteEm }}</v-chip><v-chip v-else color="orange" size="small" variant="tonal">Aguardando</v-chip></td>
            <td><v-btn v-if="!h.cienteEm" icon="mdi-delete" size="x-small" variant="text" @click="excluirHolerite(h)" /></td>
          </tr>
          <tr v-if="!holerites.length"><td colspan="6" class="text-center text-medium-emphasis">Nenhum holerite nesta competência.</td></tr>
        </tbody>
      </v-table>
    </template>

    <!-- ═══ COMUNICADOS ═══ -->
    <template v-if="aba === 'comunicados'">
      <v-card variant="outlined" class="mb-3 pa-3">
        <div class="font-weight-bold mb-2">Novo comunicado</div>
        <v-text-field v-model="com.titulo" label="Título (ex.: Novo horário de almoço)" density="compact" />
        <v-textarea v-model="com.texto" label="Texto" rows="4" auto-grow density="compact" />
        <div class="d-flex flex-wrap ga-2 align-center">
          <v-select v-model="com.localEstoqueId" :items="[{ id: null, nome: 'Todas as lojas' }, ...lojas]" item-title="nome" item-value="id" label="Para" density="compact" hide-details style="max-width: 220px" />
          <v-spacer />
          <v-btn color="primary" variant="flat" prepend-icon="mdi-send" :loading="enviandoCom" @click="publicar">Publicar</v-btn>
        </div>
        <div class="text-caption text-medium-emphasis mt-1">Aparece para cada colaboradora ao abrir o sistema e ela precisa clicar em "Li e estou ciente". O texto não pode ser alterado depois (a ciência fica ligada a ele).</div>
      </v-card>
      <v-expansion-panels>
        <v-expansion-panel v-for="c in comunicados" :key="c.id">
          <v-expansion-panel-title>
            <div class="d-flex flex-wrap align-center ga-2 w-100">
              <b :class="c.ativo ? '' : 'text-medium-emphasis'">{{ c.titulo }}</b>
              <v-chip size="x-small" variant="tonal">{{ c.loja }}</v-chip>
              <span class="text-caption">{{ c.criadoEm }}</span>
              <v-spacer />
              <v-chip size="small" :color="c.faltam.length ? 'orange' : 'success'" variant="tonal" class="mr-2">{{ c.leram.length }} leram · {{ c.faltam.length }} faltam</v-chip>
            </div>
          </v-expansion-panel-title>
          <v-expansion-panel-text>
            <div style="white-space: pre-wrap" class="mb-3">{{ c.texto }}</div>
            <div class="text-body-2"><b>Leram:</b> <span v-for="l in c.leram" :key="l.nome" class="mr-3">✔ {{ l.nome }} <span class="text-caption">({{ l.em }})</span></span></div>
            <div class="text-body-2 text-orange"><b>Faltam:</b> {{ c.faltam.join(', ') || '—' }}</div>
            <v-btn size="small" variant="text" class="mt-2" @click="arquivar(c)">{{ c.ativo ? 'Arquivar' : 'Reativar' }}</v-btn>
          </v-expansion-panel-text>
        </v-expansion-panel>
      </v-expansion-panels>
      <div v-if="!comunicados.length" class="text-medium-emphasis text-center pa-4">Nenhum comunicado ainda.</div>
    </template>

    <!-- ═══ PEDIDOS DE FÉRIAS ═══ -->
    <template v-if="aba === 'ferias'">
      <v-alert type="info" variant="tonal" density="compact" class="mb-3 text-body-2">
        A colaboradora pede em "Meu RH". Ao aprovar, as férias são registradas no período aquisitivo mais antigo com saldo e os dias já vão para a escala.
        Lembre: pagar férias + 1/3 até <b>2 dias antes</b> do início.
      </v-alert>
      <v-table density="compact">
        <thead><tr><th>Colaboradora</th><th>Período</th><th>Vende</th><th>Observação</th><th>Pedido em</th><th>Status</th><th></th></tr></thead>
        <tbody>
          <tr v-for="p in pedidos" :key="p.id">
            <td>{{ p.nome }}<div class="text-caption text-medium-emphasis">{{ p.loja }}</div></td>
            <td>{{ fmtD(p.inicio) }} a {{ fmtD(p.fim) }} ({{ p.dias }}d)</td>
            <td>{{ p.abono ? `${p.abono}d` : '—' }}</td>
            <td class="text-caption">{{ p.observacao }}</td>
            <td class="text-caption">{{ p.pedidoEm }}</td>
            <td><v-chip size="small" variant="tonal" :color="{ Pendente: 'orange', Aprovado: 'success', Recusado: 'error' }[p.status as string] ?? 'grey'">{{ p.status }}</v-chip>
              <div v-if="p.resposta" class="text-caption">{{ p.resposta }}</div></td>
            <td>
              <template v-if="p.status === 'Pendente'">
                <v-btn size="small" color="success" variant="tonal" class="mr-1" @click="responder(p, true)">Aprovar</v-btn>
                <v-btn size="small" color="error" variant="text" @click="responder(p, false)">Recusar</v-btn>
              </template>
            </td>
          </tr>
          <tr v-if="!pedidos.length"><td colspan="7" class="text-center text-medium-emphasis">Nenhum pedido.</td></tr>
        </tbody>
      </v-table>
    </template>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, watch, onMounted } from 'vue'
import { useRoute } from 'vue-router'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'
import HoleriteLoteDialog from './HoleriteLoteDialog.vue'

const auth = useAuthStore()
const notif = useNotifStore()
const route = useRoute()
const aba = ref(String(route.query.aba ?? 'holerites'))
const colaboradores = ref<any[]>([])
const lojas = ref<any[]>([])
const fmtD = (s: string) => s ? s.slice(0, 10).split('-').reverse().join('/') : ''
const erro = (e: any, m: string) => notif.erro(e?.response?.data?.mensagem ?? m)

// holerites
const lote = ref<InstanceType<typeof HoleriteLoteDialog> | null>(null)
const tiposHol = ['Mensal', 'Adiantamento', '13º 1ª parcela', '13º 2ª parcela', 'Férias', 'Rescisão']
const agora = new Date()
const mesHol = ref(`${agora.getFullYear()}-${String(agora.getMonth() + 1).padStart(2, '0')}`)
const hol = ref<any>({ usuarioId: null, tipo: 'Mensal', arquivo: null })
const holerites = ref<any[]>([])
const enviandoHol = ref(false)
async function carregarHolerites() {
  const [a, m] = mesHol.value.split('-').map(Number)
  try { holerites.value = (await api.get('/rh-extra/holerites', { params: { empresaId: auth.empresaId, ano: a, mes: m } })).data } catch (e) { erro(e, 'Erro.') }
}
async function enviarHolerite() {
  const arq = Array.isArray(hol.value.arquivo) ? hol.value.arquivo[0] : hol.value.arquivo
  if (!hol.value.usuarioId || !arq) { notif.erro('Escolha a colaboradora e o PDF.'); return }
  const [a, m] = mesHol.value.split('-')
  enviandoHol.value = true
  try {
    const fd = new FormData()
    fd.append('empresaId', auth.empresaId as string); fd.append('usuarioId', hol.value.usuarioId); fd.append('ano', a); fd.append('mes', String(Number(m)))
    fd.append('tipo', hol.value.tipo); fd.append('arquivo', arq)
    await api.post('/rh-extra/holerites', fd)
    notif.ok('Holerite enviado.'); hol.value = { usuarioId: null, tipo: hol.value.tipo, arquivo: null }
    await carregarHolerites()
  } catch (e) { erro(e, 'Erro ao enviar.') } finally { enviandoHol.value = false }
}
async function abrirHolerite(h: any) {
  const r = await api.get(`/rh-extra/holerites/${h.id}/arquivo`, { responseType: 'blob' })
  window.open(URL.createObjectURL(r.data), '_blank')
}
async function excluirHolerite(h: any) {
  if (!confirm(`Excluir o holerite de ${h.nome}?`)) return
  try { await api.delete(`/rh-extra/holerites/${h.id}`); await carregarHolerites() } catch (e) { erro(e, 'Erro.') }
}

// comunicados
const com = ref<any>({ titulo: '', texto: '', localEstoqueId: null })
const comunicados = ref<any[]>([])
const enviandoCom = ref(false)
async function carregarComunicados() {
  try { comunicados.value = (await api.get('/rh-extra/comunicados', { params: { empresaId: auth.empresaId } })).data } catch (e) { erro(e, 'Erro.') }
}
async function publicar() {
  if (!confirm('Publicar o comunicado? Depois de publicado o texto não muda.')) return
  enviandoCom.value = true
  try { await api.post('/rh-extra/comunicados', { empresaId: auth.empresaId, ...com.value }); com.value = { titulo: '', texto: '', localEstoqueId: null }; notif.ok('Comunicado publicado.'); await carregarComunicados() }
  catch (e) { erro(e, 'Erro ao publicar.') } finally { enviandoCom.value = false }
}
async function arquivar(c: any) { await api.post(`/rh-extra/comunicados/${c.id}/arquivar`); await carregarComunicados() }

// férias
const pedidos = ref<any[]>([])
const pendFerias = computed(() => pedidos.value.filter(p => p.status === 'Pendente').length)
async function carregarPedidos() {
  try { pedidos.value = (await api.get('/rh-extra/pedidos-ferias', { params: { empresaId: auth.empresaId } })).data } catch (e) { erro(e, 'Erro.') }
}
async function responder(p: any, aprovar: boolean) {
  let resposta: string | null = null
  if (aprovar) { if (!confirm(`Aprovar as férias de ${p.nome} de ${fmtD(p.inicio)} a ${fmtD(p.fim)}? Os dias vão para a escala.`)) return }
  else { resposta = prompt('Motivo da recusa (ela vai ver):'); if (!resposta) return }
  try { await api.post(`/rh-extra/pedidos-ferias/${p.id}/responder`, { aprovar, resposta }); notif.ok(aprovar ? 'Férias aprovadas e lançadas na escala.' : 'Pedido recusado.'); await carregarPedidos() }
  catch (e) { erro(e, 'Erro.') }
}

watch(aba, a => { if (a === 'holerites') carregarHolerites(); if (a === 'comunicados') carregarComunicados(); if (a === 'ferias') carregarPedidos() })
onMounted(async () => {
  try {
    colaboradores.value = (await api.get('/rh-extra/colaboradores', { params: { empresaId: auth.empresaId } })).data
    lojas.value = (await api.get('/locais-estoque', { params: { empresaId: auth.empresaId } })).data?.filter?.((l: any) => l.ativo !== false) ?? []
  } catch { /* segue */ }
  carregarHolerites(); carregarPedidos(); if (aba.value === 'comunicados') carregarComunicados()
})
</script>
