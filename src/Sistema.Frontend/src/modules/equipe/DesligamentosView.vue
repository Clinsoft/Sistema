<template>
  <div class="pa-4">
    <div class="d-flex flex-wrap align-center ga-3 mb-3">
      <div>
        <div class="text-h5 font-weight-bold">Desligamentos</div>
        <div class="text-caption text-medium-emphasis">Checklist para não esquecer nada na saída: devoluções, acessos, eSocial, guias e prazos</div>
      </div>
      <v-spacer />
      <v-btn color="primary" variant="flat" prepend-icon="mdi-plus" @click="novo()">Novo desligamento</v-btn>
    </div>

    <v-alert v-if="dados?.semChecklist?.length" type="warning" variant="tonal" density="compact" class="mb-3">
      Desativadas sem checklist:
      <div v-for="s in dados.semChecklist" :key="s.usuarioId" class="d-flex flex-wrap align-center ga-2 mt-1">
        <b>{{ s.nome }}</b>
        <v-btn size="small" variant="tonal" @click="novo(s.usuarioId, s.desativadaEm)">Abrir checklist</v-btn>
        <v-btn size="small" variant="text" @click="tirarDaLista(s)">Tirar da lista</v-btn>
      </div>
    </v-alert>

    <v-row>
      <v-col v-for="c in dados?.checklists ?? []" :key="c.id" cols="12" md="6">
        <v-card variant="outlined">
          <v-card-title class="d-flex align-center">
            {{ c.nome }}
            <v-spacer />
            <v-chip size="small" :color="c.concluido ? 'success' : 'orange'" variant="tonal">{{ feitos(c) }}/{{ itens.length }}</v-chip>
          </v-card-title>
          <v-card-subtitle class="text-wrap">{{ c.loja }} · {{ motivoTxt(c.motivo) }}{{ c.dataComunicacao ? ` em ${fmtD(c.dataComunicacao)}` : '' }} · último dia {{ fmtD(c.dataSaida) }}</v-card-subtitle>
          <v-card-text>
            <v-progress-linear :model-value="feitos(c) / itens.length * 100" :color="c.concluido ? 'success' : 'orange'" class="mb-2" />
            <v-alert v-if="!c.itens.rescisaoPaga" :type="diasAte(c.prazo) <= 3 ? 'error' : 'info'" variant="tonal" density="compact" class="mb-2 text-body-2">
              Pagar a rescisão até <b>{{ fmtD(c.prazo) }}</b> ({{ diaSemana(c.prazo) }}{{ diasAte(c.prazo) < 0 ? ' — ATRASADA' : '' }})
              <div class="mt-1"><v-btn size="small" variant="tonal" prepend-icon="mdi-cash-minus" @click="rescisaoRef?.abrir(c.usuarioId)">Lançar valor da rescisão</v-btn></div>
            </v-alert>
            <v-alert v-if="!c.dataComunicacao || !c.temArquivo || c.diasNaEscala" type="warning" variant="tonal" density="compact" class="mb-2 text-body-2">
              <div v-if="!c.dataComunicacao">Falta informar o dia do pedido ou da dispensa.</div>
              <div v-if="!c.temArquivo">Falta anexar o print do pedido ou da dispensa.</div>
              <div v-if="c.diasNaEscala">Ainda está em <b>{{ c.diasNaEscala }}</b> dia(s) da escala depois da saída: abra e salve para retirar.</div>
            </v-alert>
            <v-alert v-if="c.diasPoucaGente.length" type="warning" variant="tonal" density="compact" class="mb-2 text-body-2">
              {{ c.loja }} com menos de 2 pessoas em: <b>{{ c.diasPoucaGente.map((d: string) => fmtD(d).slice(0, 5)).join(', ') }}</b>.
              <router-link to="/equipe/escala">Ajustar a escala</router-link>
            </v-alert>
            <v-alert v-if="!c.itens.exame" :type="c.exame ? 'success' : 'info'" variant="tonal" density="compact" class="mb-2 text-body-2">
              <template v-if="c.exame">Exame demissional recebido (feito em {{ fmtD(c.exame.data) }}). Confira e marque no checklist.</template>
              <template v-else>Falta o exame demissional.</template>
              <div class="d-flex flex-wrap ga-2 mt-1">
                <v-btn v-if="c.exame" size="small" variant="tonal" prepend-icon="mdi-stethoscope" @click="verExame(c)">Ver exame</v-btn>
                <v-btn size="small" variant="tonal" prepend-icon="mdi-link-variant" @click="copiarLinkExame(c)">Copiar link para enviar o exame</v-btn>
              </div>
            </v-alert>
            <v-btn v-else-if="c.exame" size="small" variant="tonal" class="mr-2" prepend-icon="mdi-stethoscope" @click="verExame(c)">Ver exame</v-btn>
            <v-btn v-if="c.temArquivo" size="small" variant="tonal" class="mr-2" prepend-icon="mdi-paperclip" @click="verArquivo(c)">Ver print</v-btn>
            <v-btn size="small" variant="tonal" @click="editar(c)">Abrir checklist</v-btn>
            <v-btn size="small" variant="text" color="error" class="ml-2" @click="excluir(c)">Excluir</v-btn>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>
    <div v-if="dados && !dados.checklists.length" class="text-center text-medium-emphasis pa-6">Nenhum desligamento em andamento.</div>

    <LancarRescisaoDialog ref="rescisaoRef" />

    <v-dialog v-model="dlg" max-width="620" scrollable>
      <v-card v-if="form">
        <v-card-title>Checklist de desligamento</v-card-title>
        <v-card-text>
          <v-select v-model="form.usuarioId" :items="colaboradores" item-title="nome" item-value="id" label="Colaboradora" density="compact" :disabled="!!form.existente" @update:model-value="carregarPessoa" />
          <v-select v-model="form.motivo" :items="motivos" item-title="t" item-value="v" label="Motivo" density="compact" @update:model-value="ajustarAviso" />
          <v-text-field v-model="form.dataComunicacao" type="date" :max="hoje()" density="compact"
            :label="form.motivo === 'PedidoDemissao' ? 'Dia em que pediu demissão' : form.motivo === 'FimExperiencia' ? 'Dia em que foi avisada do fim da experiência' : form.motivo === 'Acordo' ? 'Dia do acordo' : 'Dia em que foi mandada embora'"
            @update:model-value="sugerirSaida" />
          <v-select v-model="form.aviso" :items="avisosDoMotivo" item-title="t" item-value="v" label="Aviso prévio" density="compact" @update:model-value="sugerirSaida" />
          <v-text-field v-model="form.dataSaida" type="date" :min="form.dataComunicacao" label="Último dia de trabalho" density="compact" />
          <v-file-input v-model="arquivo" accept="image/*,.pdf" prepend-icon="" prepend-inner-icon="mdi-paperclip" density="compact"
            :label="form.temArquivo ? 'Trocar o print (já tem um anexado)' : 'Print do pedido de demissão ou da dispensa'" />
          <v-alert type="info" variant="tonal" density="compact" class="mb-2 text-body-2">
            Pagar a rescisão e entregar os documentos até <b>{{ fmtD(prazoForm.data) }}</b> ({{ diaSemana(prazoForm.data) }}).
            São 10 dias a partir de {{ fmtD(prazoForm.inicio) }}<template v-if="prazoForm.antecipado">, antecipados porque {{ fmtD(prazoForm.cheio) }} não é dia útil</template>. Atraso gera multa de 1 salário.
            A previsão de valores fica em RH → Colaboradores → 🧮.
          </v-alert>
          <v-alert type="warning" variant="tonal" density="compact" class="mb-2 text-body-2">
            Ao salvar, sai da escala tudo depois de <b>{{ fmtD(form.dataSaida) }}</b>, e o acesso ao sistema é bloqueado {{ saidaFutura ? 'quando esse dia passar' : 'agora' }}.
          </v-alert>
          <template v-if="pedeExame">
            <div class="d-flex ga-2">
              <v-text-field v-model="form.rg" label="RG" maxlength="20" density="compact" />
              <v-text-field v-model="form.dataNascimento" label="Data de nascimento" type="date" density="compact" />
            </div>
            <PedidoExame :pessoa="{ ...pessoa, rg: form.rg, nascimento: form.dataNascimento }" tipo="Demissional" />
          </template>
          <v-checkbox v-for="i in itens.filter(x => x !== 'acessoSistema')" :key="i" v-model="form.itens[i]" :label="rotulos[i]" density="compact" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="dlg = false">Fechar</v-btn><v-btn color="primary" variant="flat" :loading="salvando" @click="salvar">Salvar</v-btn></v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'
import LancarRescisaoDialog from './LancarRescisaoDialog.vue'
import PedidoExame from './PedidoExame.vue'
import { lojaPedeExame } from './mensagemExame'

const auth = useAuthStore()
const notif = useNotifStore()
const dados = ref<any>(null)
const colaboradores = ref<any[]>([])
const itens = ref<string[]>([])
const dlg = ref(false)
const rescisaoRef = ref<InstanceType<typeof LancarRescisaoDialog> | null>(null)
const form = ref<any>(null)
const salvando = ref(false)
const rotulos: Record<string, string> = {
  aviso: 'Aviso prévio / pedido de demissão assinado (ou comunicado de fim de experiência)',
  exame: 'Exame demissional feito (ASO apto) — obrigatório se o último exame tem mais de 135 dias',
  uniforme: 'Uniforme e EPIs devolvidos', cracha: 'Crachá devolvido', chaves: 'Chaves / cartões / armário devolvidos',
  acessoSistema: 'Acesso ao sistema desativado (Colaboradores → desativar)', acessoWhatsapp: 'Saiu dos grupos e do WhatsApp da loja',
  pinPonto: 'PIN do ponto bloqueado', espelhoPonto: 'Espelho de ponto do último mês conferido e aceito',
  esocial: 'Contador informou o desligamento no eSocial (S-2299)', rescisaoPaga: 'Rescisão paga (TRCT assinado)',
  guias: 'Guias entregues: FGTS (chave de saque) e seguro-desemprego, se tiver direito',
  homologacao: 'CTPS Digital atualizada / documentos entregues', entrevista: 'Entrevista de desligamento feita (RH → Avaliações)',
}
const motivos = [
  { v: 'PedidoDemissao', t: 'Pedido de demissão' }, { v: 'SemJustaCausa', t: 'Dispensa sem justa causa' },
  { v: 'FimExperiencia', t: 'Fim da experiência' }, { v: 'Acordo', t: 'Acordo (484-A)' }, { v: 'JustaCausa', t: 'Justa causa' },
]
const motivoTxt = (m: string) => motivos.find(x => x.v === m)?.t ?? m
const fmtD = (s: string) => s ? s.slice(0, 10).split('-').reverse().join('/') : ''
const somar = (s: string, n: number) => { const d = new Date(s + 'T12:00'); d.setDate(d.getDate() + n); return d.toISOString().slice(0, 10) }
const diaSemana = (s: string) => s ? new Date(s + 'T12:00').toLocaleDateString('pt-BR', { weekday: 'long' }) : ''
const diasAte = (s: string) => Math.round((new Date(s + 'T12:00').getTime() - new Date(hoje() + 'T12:00').getTime()) / 86400000)
const avisos = [
  { v: 'Trabalhado', t: 'Vai trabalhar o aviso', m: ['PedidoDemissao', 'SemJustaCausa', 'Acordo'] },
  { v: 'NaoCumprido', t: 'Não vai cumprir o aviso', m: ['PedidoDemissao'] },
  { v: 'Dispensado', t: 'A empresa dispensou do aviso', m: ['PedidoDemissao'] },
  { v: 'Indenizado', t: 'Aviso pago (não trabalha)', m: ['SemJustaCausa', 'Acordo'] },
  { v: 'NaoSeAplica', t: 'Não tem aviso', m: ['PedidoDemissao', 'SemJustaCausa', 'FimExperiencia', 'JustaCausa'] },
]
const avisosDoMotivo = computed(() => avisos.filter(a => a.m.includes(form.value?.motivo)))
const arquivo = ref<any>(null)
const saidaFutura = computed(() => !!form.value && (form.value.dataSaida > hoje() || (form.value.dataSaida === hoje() && form.value.aviso === 'Trabalhado')))
// Mesma regra do servidor: 10 dias, antecipando se cair em fim de semana ou feriado
const prazoForm = computed(() => {
  const f = form.value
  const inicio = f?.aviso === 'Trabalhado' ? f.dataSaida : (f?.dataComunicacao || f?.dataSaida)
  if (!inicio) return { data: '', inicio: '', cheio: '', antecipado: false }
  const loja = colaboradores.value.find(c => c.id === f.usuarioId)?.localEstoqueId
  const fer = (dados.value?.feriados ?? []).filter((x: any) => !x.localEstoqueId || x.localEstoqueId === loja).map((x: any) => x.data)
  const cheio = somar(inicio, 10)
  let d = cheio
  while ([0, 6].includes(new Date(d + 'T12:00').getDay()) || fer.includes(d) || d.endsWith('-01-01') || d.endsWith('-12-25')) d = somar(d, -1)
  return { data: d, inicio, cheio, antecipado: d !== cheio }
})
function ajustarAviso() {
  if (!avisosDoMotivo.value.some(a => a.v === form.value.aviso)) form.value.aviso = avisosDoMotivo.value.length === 1 ? avisosDoMotivo.value[0].v : null
  sugerirSaida()
}
function sugerirSaida() {
  const f = form.value
  if (f.dataComunicacao) f.dataSaida = f.aviso === 'Trabalhado' ? somar(f.dataComunicacao, 30) : f.dataComunicacao
}
async function verArquivo(c: any) {
  const r = await api.get(`/rh-extra/desligamentos/${c.id}/arquivo`, { responseType: 'blob' })
  window.open(URL.createObjectURL(r.data), '_blank')
}
async function verExame(c: any) {
  const r = await api.get(`/rh-pasta/registros/${c.exame.id}/arquivo`, { responseType: 'blob' })
  window.open(URL.createObjectURL(r.data), '_blank')
}
// Quem saiu não entra mais no sistema: envia o exame por um link sem login
async function copiarLinkExame(c: any) {
  const { token } = (await api.post(`/rh-extra/desligamentos/${c.id}/link-exame`)).data
  const link = `${window.location.origin}/#/exame/${token}`
  const msg = `Oi, ${c.nome.split(' ')[0]}! Para concluir a sua rescisão, envie a foto ou o PDF do exame demissional (ASO) por este link: ${link}\n\nNão precisa de senha. É só escolher o arquivo e tocar em Enviar exame.`
  try { await navigator.clipboard.writeText(msg); notif.ok('Mensagem com o link copiada. É só colar na conversa.') } catch { prompt('Copie a mensagem:', msg) }
}
// Pedido de exame demissional (Araçatuba): RG e nascimento vêm da ficha ou da admissão
const pessoa = ref<any>({})
const pedeExame = computed(() => !!form.value?.usuarioId && lojaPedeExame(colaboradores.value.find(c => c.id === form.value.usuarioId)?.loja))
async function carregarPessoa() {
  const id = form.value.usuarioId
  pessoa.value = {}; form.value.rg = ''; form.value.dataNascimento = ''
  if (!id) return
  try {
    const p = (await api.get(`/rh-extra/desligamentos/pessoa/${id}`, { params: { empresaId: auth.empresaId } })).data
    if (form.value?.usuarioId !== id) return
    pessoa.value = p; form.value.rg = p.rg ?? ''; form.value.dataNascimento = p.dataNascimento ?? ''
  } catch { /* o aviso do erro já aparece */ }
}
const feitos = (c: any) => itens.value.filter(i => c.itens[i]).length
const hoje = () => new Date(Date.now() - new Date().getTimezoneOffset() * 60000).toISOString().slice(0, 10)

async function carregar() {
  try {
    const [d, c] = await Promise.all([
      api.get('/rh-extra/desligamentos', { params: { empresaId: auth.empresaId } }),
      api.get('/rh-extra/colaboradores', { params: { empresaId: auth.empresaId, inativos: true } }),
    ])
    dados.value = d.data; itens.value = d.data.itens; colaboradores.value = c.data
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao carregar.') }
}
function novo(usuarioId: string | null = null, data: string | null = null) {
  arquivo.value = null
  form.value = { existente: false, usuarioId, dataComunicacao: data ?? hoje(), aviso: null, temArquivo: false, dataSaida: data ?? hoje(), motivo: 'PedidoDemissao', itens: Object.fromEntries(itens.value.map(i => [i, false])) }
  dlg.value = true
  carregarPessoa()
}
function editar(c: any) { arquivo.value = null; form.value = { existente: true, usuarioId: c.usuarioId, dataComunicacao: c.dataComunicacao, aviso: c.aviso, temArquivo: c.temArquivo, dataSaida: c.dataSaida, motivo: c.motivo, itens: { ...c.itens } }; dlg.value = true; carregarPessoa() }
async function salvar() {
  if (!form.value.usuarioId) { notif.erro('Escolha a colaboradora.'); return }
  if (!form.value.dataComunicacao) { notif.erro('Informe o dia do pedido de demissão ou da dispensa.'); return }
  if (!form.value.aviso) { notif.erro('Informe como fica o aviso prévio.'); return }
  salvando.value = true
  try {
    const r = (await api.put('/rh-extra/desligamentos', { empresaId: auth.empresaId, ...form.value, rg: form.value.rg || null, dataNascimento: form.value.dataNascimento || null })).data
    const arq = Array.isArray(arquivo.value) ? arquivo.value[0] : arquivo.value
    if (arq) {
      const fd = new FormData(); fd.append('arquivo', arq)
      try { await api.post(`/rh-extra/desligamentos/${r.id}/arquivo`, fd) }
      catch { form.value.existente = true; await carregar(); return }   // o aviso do erro já aparece; o resto foi salvo
    }
    notif.ok([r.concluido ? 'Checklist concluído ✔' : 'Desligamento salvo.', r.diasRemovidos ? `${r.diasRemovidos} dia(s) retirados da escala.` : '', r.desativado ? 'Acesso bloqueado.' : ''].filter(Boolean).join(' '))
    dlg.value = false; await carregar()
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao salvar.') } finally { salvando.value = false }
}
async function tirarDaLista(s: any) {
  if (!confirm(`Tirar ${s.nome} da lista? Use quando a saída já está resolvida. O cadastro e os pagamentos continuam guardados.`)) return
  try {
    await api.post(`/rh-extra/desligamentos/dispensar/${s.usuarioId}`, null, { params: { empresaId: auth.empresaId } })
    notif.ok(`${s.nome} saiu da lista.`); await carregar()
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao tirar da lista.') }
}
async function excluir(c: any) {
  if (!confirm(`Excluir o checklist de ${c.nome}?`)) return
  await api.delete(`/rh-extra/desligamentos/${c.id}`); await carregar()
}
onMounted(carregar)
</script>
