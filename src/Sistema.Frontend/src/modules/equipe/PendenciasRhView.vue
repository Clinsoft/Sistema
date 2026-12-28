<template>
  <div class="pa-4">
    <div class="d-flex flex-wrap align-center ga-3 mb-4">
      <div>
        <div class="text-h5 font-weight-bold">Pendências do RH</div>
        <div class="text-caption text-medium-emphasis">Prazos que custam caro quando passam: férias, contrato de experiência e rescisão</div>
      </div>
      <v-spacer />
      <v-btn variant="tonal" prepend-icon="mdi-refresh" :loading="carregando" @click="carregar">Atualizar</v-btn>
    </div>

    <!-- resumo -->
    <div class="d-flex flex-wrap ga-3 mb-4">
      <v-card v-for="c in cards" :key="c.nivel" :color="c.cor" variant="tonal" class="pa-3" min-width="180">
        <div class="text-h4 font-weight-bold">{{ pend.filter(p => p.nivel === c.nivel).length }}</div>
        <div class="text-body-2">{{ c.rotulo }}</div>
      </v-card>
    </div>

    <v-alert v-if="!carregando && !pend.length" type="success" variant="tonal" class="mb-4">
      Nenhuma pendência de RH no momento. 🎉
    </v-alert>

    <v-card v-for="p in pend" :key="p.tipo + p.usuarioId + p.titulo" variant="outlined" class="mb-2 pa-3"
      :style="{ borderLeft: `4px solid ${corBorda(p.nivel)}` }">
      <div class="d-flex flex-wrap align-center ga-2">
        <v-icon :icon="icone(p.tipo)" :color="corNivel(p.nivel)" />
        <div class="font-weight-bold">{{ p.nome }}</div>
        <span v-if="p.loja" class="text-caption text-medium-emphasis">· {{ p.loja }}</span>
        <v-chip size="small" :color="corNivel(p.nivel)" variant="tonal">{{ p.titulo }}</v-chip>
        <v-spacer />
        <span v-if="p.diasRestantes != null" class="text-caption font-weight-medium" :class="p.diasRestantes < 0 ? 'text-error' : ''">
          {{ p.diasRestantes < 0 ? `atrasado ${-p.diasRestantes} dia(s)` : p.diasRestantes === 0 ? 'HOJE' : `faltam ${p.diasRestantes} dia(s)` }}
        </span>
        <v-btn v-if="p.tipo === 'ferias'" size="small" color="primary" variant="flat" prepend-icon="mdi-beach"
          @click="abrirFerias(p.usuarioId, p.nome, p.extra?.aquisitivoInicio, p.extra?.faltam)">Registrar férias</v-btn>
        <v-btn v-else-if="p.tipo === 'rescisao' && p.titulo.startsWith('Desativada')" size="small" color="primary" variant="flat"
          prepend-icon="mdi-cash-minus" @click="rescisaoRef?.abrir(p.usuarioId)">Lançar rescisão</v-btn>
        <v-btn v-else-if="p.tipo === 'rescisao'" size="small" variant="tonal" to="/financeiro/contas-pagar">Contas a Pagar</v-btn>
        <v-btn v-else-if="['aso','treinamento'].includes(p.tipo)" size="small" variant="tonal" :to="`/equipe/pasta?u=${p.usuarioId}`">Abrir pasta</v-btn>
        <v-btn v-else-if="p.tipo === 'ponto'" size="small" variant="tonal" to="/equipe/ponto">Ponto</v-btn>
        <v-btn v-else-if="p.tipo === 'avaliacao'" size="small" color="primary" variant="flat" :to="`/equipe/avaliacoes?u=${p.usuarioId}&ref=${p.extra?.referencia}`">Avaliar</v-btn>
        <v-btn v-else-if="['documento','regulamento'].includes(p.tipo)" size="small" variant="tonal" to="/equipe/documentos">Documentos</v-btn>
        <v-btn v-else-if="p.tipo === 'advertencia'" size="small" variant="tonal" to="/equipe/advertencias">Advertências</v-btn>
        <v-btn v-else-if="p.tipo === '13'" size="small" variant="tonal" to="/equipe/13-salario">13º salário</v-btn>
        <v-btn v-else-if="p.tipo === 'pedido-ferias'" size="small" variant="tonal" to="/equipe/comunicacao?aba=ferias">Responder</v-btn>
        <v-btn v-else-if="p.tipo === 'feriado'" size="small" variant="tonal" to="/equipe/feriados">Feriados</v-btn>
        <v-btn v-else-if="p.tipo === 'desligamento'" size="small" variant="tonal" to="/equipe/desligamentos">Checklist</v-btn>
        <v-btn v-else-if="p.tipo === 'cat'" size="small" variant="tonal" to="/equipe/acidentes">CAT</v-btn>
        <v-btn v-else-if="p.tipo === 'cadastro'" size="small" variant="tonal" to="/cadastros/colaboradores">Abrir cadastro</v-btn>
      </div>
      <div class="text-body-2 mt-1 text-medium-emphasis">{{ p.detalhe }}</div>
    </v-card>

    <!-- férias de todas -->
    <div class="text-h6 font-weight-bold mt-6 mb-2">Férias da equipe</div>
    <v-card variant="outlined">
      <v-table density="comfortable">
        <thead>
          <tr><th>Colaboradora</th><th>Loja</th><th>Admissão</th><th>Período atual / pendentes</th><th>Férias registradas</th><th></th></tr>
        </thead>
        <tbody>
          <tr v-for="f in feriasLista" :key="f.id">
            <td class="font-weight-medium">{{ f.nome }}</td>
            <td>{{ f.loja || '—' }}</td>
            <td>{{ fmtD(f.admissao) }}</td>
            <td>
              <div v-for="pr in f.periodos" :key="pr.inicio" class="text-caption">
                {{ fmtD(pr.inicio) }}–{{ fmtD(pr.fim) }}:
                <b v-if="!pr.completo" class="text-medium-emphasis">em aquisição</b>
                <b v-else-if="pr.usados >= 30" class="text-success">concedidas</b>
                <b v-else :class="pr.limite < hojeIso ? 'text-error' : 'text-warning'">
                  {{ 30 - pr.usados }} dia(s) a conceder até {{ fmtD(pr.limite) }}
                </b>
              </div>
            </td>
            <td>
              <div v-for="r in f.registros" :key="r.id" class="text-caption d-flex align-center ga-1">
                {{ fmtD(r.inicio) }}–{{ fmtD(r.fim) }} ({{ r.dias }}d<span v-if="r.abono"> + {{ r.abono }} vendidos</span>)
                <v-btn icon="mdi-close" size="x-small" variant="text" color="error" @click="excluirFerias(r.id)" />
              </div>
              <span v-if="!f.registros.length" class="text-disabled">—</span>
            </td>
            <td><v-btn size="small" variant="text" prepend-icon="mdi-beach" @click="abrirFerias(f.id, f.nome)">Registrar</v-btn></td>
          </tr>
          <tr v-if="!feriasLista.length"><td colspan="6" class="text-center text-medium-emphasis pa-4">Nenhuma colaboradora CLT com data de admissão.</td></tr>
        </tbody>
      </v-table>
    </v-card>

    <LancarRescisaoDialog ref="rescisaoRef" @salvo="carregar" />

    <!-- registrar férias -->
    <v-dialog v-model="dlg" max-width="500">
      <v-card v-if="form">
        <v-card-title>Registrar férias — {{ form.nome }}</v-card-title>
        <v-card-text>
          <v-select v-model="form.aquisitivoInicio" :items="periodosDe(form.usuarioId)" item-title="t" item-value="v"
            label="Período aquisitivo" density="compact" />
          <v-row dense>
            <v-col cols="6"><v-text-field v-model="form.inicio" type="date" label="1º dia de férias" density="compact" /></v-col>
            <v-col cols="3"><v-text-field v-model.number="form.dias" type="number" min="5" max="30" label="Dias" density="compact" /></v-col>
            <v-col cols="3"><v-text-field v-model.number="form.abono" type="number" min="0" max="10" label="Vendidos" density="compact" /></v-col>
          </v-row>
          <v-text-field v-model="form.observacao" label="Observação" density="compact" />
          <v-checkbox v-model="form.marcarEscala" label="Marcar os dias como Férias na escala" density="compact" hide-details />
          <div class="text-caption text-medium-emphasis mt-2">
            Regras: até 3 períodos (um com 14+ dias, os outros com 5+); aviso à colaboradora com 30 dias de antecedência;
            pagamento até 2 dias antes do início; não pode começar nos 2 dias antes de feriado ou folga semanal.
          </div>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="dlg = false">Cancelar</v-btn>
          <v-btn color="primary" variant="flat" :loading="salvando" :disabled="!form.aquisitivoInicio || !form.inicio" @click="salvarFerias">Salvar</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>

<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'
import LancarRescisaoDialog from './LancarRescisaoDialog.vue'

const auth = useAuthStore()
const notif = useNotifStore()
const pend = ref<any[]>([])
const rescisaoRef = ref<InstanceType<typeof LancarRescisaoDialog> | null>(null)
const feriasLista = ref<any[]>([])
const carregando = ref(false)
const hojeIso = new Date().toISOString().slice(0, 10)
const fmtD = (s: string) => s ? s.slice(0, 10).split('-').reverse().join('/') : ''
const cards = [
  { nivel: 'vencida', rotulo: 'Vencidas / atrasadas', cor: 'error' },
  { nivel: 'urgente', rotulo: 'Urgentes', cor: 'orange-darken-2' },
  { nivel: 'atencao', rotulo: 'Para programar', cor: 'blue-grey' },
  { nivel: 'info', rotulo: 'Aniversários / tempo de casa', cor: 'teal' },
]
const corNivel = (n: string) => n === 'vencida' ? 'error' : n === 'urgente' ? 'orange-darken-2' : n === 'info' ? 'teal' : 'blue-grey'
const corBorda = (n: string) => n === 'vencida' ? '#c62828' : n === 'urgente' ? '#ef6c00' : n === 'info' ? '#00897b' : '#78909c'
const icone = (t: string) => ({ ferias: 'mdi-beach', experiencia: 'mdi-account-clock-outline', rescisao: 'mdi-account-remove-outline', cadastro: 'mdi-card-account-details-outline', advertencia: 'mdi-alert-octagon-outline', aso: 'mdi-stethoscope', ponto: 'mdi-clock-alert-outline', avaliacao: 'mdi-clipboard-check-outline', documento: 'mdi-file-certificate-outline', regulamento: 'mdi-book-open-variant', treinamento: 'mdi-school-outline', aniversario: 'mdi-cake-variant-outline', 'tempo-casa': 'mdi-party-popper', '13': 'mdi-gift-outline', 'pedido-ferias': 'mdi-beach', feriado: 'mdi-calendar-star', desligamento: 'mdi-exit-run', cat: 'mdi-hospital-box-outline' } as Record<string, string>)[t] ?? 'mdi-alert'

async function carregar() {
  carregando.value = true
  try {
    const [a, b] = await Promise.all([
      api.get('/rh/pendencias', { params: { empresaId: auth.empresaId } }),
      api.get('/rh/ferias', { params: { empresaId: auth.empresaId } }),
    ])
    pend.value = a.data; feriasLista.value = b.data
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao carregar.') }
  finally { carregando.value = false }
}

// ── férias ──
const dlg = ref(false)
const salvando = ref(false)
const form = ref<any>(null)
function periodosDe(uid: string) {
  const f = feriasLista.value.find(x => x.id === uid)
  return (f?.periodos ?? []).map((p: any) => ({ v: p.inicio,
    t: `${fmtD(p.inicio)}–${fmtD(p.fim)} · ${30 - p.usados} dia(s) disponível(is)${p.completo ? '' : ' (em aquisição — férias antecipadas)'}` }))
}
function abrirFerias(usuarioId: string, nome: string, aquisitivo?: string, faltam?: number) {
  const ps = periodosDe(usuarioId)
  form.value = { usuarioId, nome, aquisitivoInicio: aquisitivo ?? ps[0]?.v ?? null, inicio: '', dias: Math.min(faltam ?? 30, 30), abono: 0,
    observacao: '', marcarEscala: true }
  dlg.value = true
}
async function salvarFerias() {
  salvando.value = true
  try {
    const f = form.value
    const r = await api.post('/rh/ferias', { empresaId: auth.empresaId, usuarioId: f.usuarioId, aquisitivoInicio: f.aquisitivoInicio,
      inicio: f.inicio, dias: Number(f.dias) || 0, abono: Number(f.abono) || 0, observacao: f.observacao, marcarEscala: f.marcarEscala })
    notif.ok(`Férias registradas${r.data.marcados ? ` — ${r.data.marcados} dia(s) marcados na escala` : ''}.`)
    dlg.value = false
    await carregar()
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao salvar.') }
  finally { salvando.value = false }
}
async function excluirFerias(id: string) {
  if (!confirm('Excluir este registro de férias? Os dias marcados como Férias na escala ficam vazios.')) return
  try { await api.delete(`/rh/ferias/${id}`); await carregar() }
  catch { notif.erro('Erro ao excluir.') }
}
onMounted(carregar)
</script>
