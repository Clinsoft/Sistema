<template>
  <div class="pa-4">
    <div class="d-flex flex-wrap align-center ga-3 mb-4">
      <div>
        <div class="text-h5 font-weight-bold">Advertências</div>
        <div class="text-caption text-medium-emphasis">Medidas disciplinares: verbal → escrita → suspensão. Registre, imprima, colha a assinatura e anexe.</div>
      </div>
      <v-spacer />
      <v-select v-model="filtroUsuario" :items="colaboradores" item-title="nome" item-value="id" label="Colaboradora" clearable
        density="compact" hide-details style="max-width: 260px" />
      <v-btn color="primary" prepend-icon="mdi-plus" @click="novo()">Nova advertência</v-btn>
    </div>

    <!-- resumo por pessoa (12 meses) -->
    <div class="d-flex flex-wrap ga-3 mb-4">
      <v-card v-for="r in resumo" :key="r.usuarioId" variant="tonal" :color="r.suspensoes ? 'error' : r.escritas >= 2 ? 'orange-darken-2' : 'blue-grey'"
        class="pa-3" min-width="200" @click="filtroUsuario = r.usuarioId">
        <div class="font-weight-bold">{{ r.nome }}</div>
        <div class="text-caption">últimos 12 meses</div>
        <div class="text-body-2">{{ r.verbais }} verbal · {{ r.escritas }} escrita · {{ r.suspensoes }} suspensão</div>
      </v-card>
    </div>

    <v-card variant="outlined">
      <v-table density="comfortable">
        <thead>
          <tr><th>Data</th><th>Colaboradora</th><th>Tipo</th><th>Motivo</th><th>Fato</th><th>Assinatura</th><th class="text-right">Ações</th></tr>
        </thead>
        <tbody>
          <tr v-for="a in filtradas" :key="a.id">
            <td>{{ fmtD(a.data) }}</td>
            <td>
              <div class="font-weight-medium">{{ a.nome }}</div>
              <div class="text-caption text-medium-emphasis">{{ a.loja || '' }}<span v-if="!a.ativo"> · inativa</span></div>
            </td>
            <td>
              <v-chip size="small" :color="corTipo(a.tipo)" variant="tonal">{{ rotuloTipo(a) }}</v-chip>
              <div v-if="a.anteriores12m" class="text-caption text-medium-emphasis">{{ a.anteriores12m }} anterior(es) em 12m</div>
            </td>
            <td>{{ a.motivo }}</td>
            <td style="max-width: 340px" class="text-caption">{{ a.descricao }}</td>
            <td>
              <v-chip v-if="a.tipo === 'Verbal'" size="x-small" variant="text">—</v-chip>
              <v-btn v-else-if="a.assinada" size="small" variant="text" color="success" prepend-icon="mdi-paperclip" @click="baixar(a)">Assinada</v-btn>
              <v-chip v-else-if="a.recusouAssinar" size="small" color="warning" variant="tonal">Recusou (testemunhas)</v-chip>
              <v-chip v-else size="small" color="error" variant="tonal">Falta assinar</v-chip>
            </td>
            <td class="text-right text-no-wrap">
              <v-btn v-if="a.tipo !== 'Verbal'" icon="mdi-printer" size="small" variant="text" title="Imprimir documento" @click="imprimir(a)" />
              <v-btn v-if="a.tipo !== 'Verbal'" icon="mdi-upload" size="small" variant="text" title="Anexar via assinada" @click="escolherArquivo(a)" />
              <v-btn icon="mdi-pencil" size="small" variant="text" @click="editar(a)" />
              <v-btn icon="mdi-delete" size="small" variant="text" color="error" @click="excluir(a)" />
            </td>
          </tr>
          <tr v-if="!filtradas.length"><td colspan="7" class="text-center text-medium-emphasis pa-4">Nenhuma advertência registrada.</td></tr>
        </tbody>
      </v-table>
    </v-card>
    <input ref="inputArq" type="file" accept="image/*,application/pdf" style="display:none" @change="enviarArquivo" />

    <v-dialog v-model="dlg" max-width="620">
      <v-card v-if="form">
        <v-card-title>{{ form.id ? 'Editar' : 'Nova' }} advertência</v-card-title>
        <v-card-text>
          <v-select v-model="form.usuarioId" :items="colaboradores" item-title="nome" item-value="id" label="Colaboradora" density="compact"
            :disabled="!!form.id" />
          <v-alert v-if="historico.length" type="info" variant="tonal" density="compact" class="mb-3">
            Nos últimos 12 meses: {{ historico.map(h => `${rotuloTipo(h)} (${fmtD(h.data)})`).join(', ') }}.
            {{ sugestao }}
          </v-alert>
          <v-btn-toggle v-model="form.tipo" mandatory color="primary" density="compact" class="mb-3">
            <v-btn value="Verbal">Verbal</v-btn><v-btn value="Escrita">Escrita</v-btn><v-btn value="Suspensao">Suspensão</v-btn>
          </v-btn-toggle>
          <v-row dense>
            <v-col cols="6"><v-text-field v-model="form.dataFato" type="date" label="Data do fato" density="compact" /></v-col>
            <v-col cols="6"><v-text-field v-model="form.data" type="date" label="Data da aplicação" density="compact" /></v-col>
          </v-row>
          <v-text-field v-if="form.tipo === 'Suspensao'" v-model.number="form.diasSuspensao" type="number" min="1" max="30"
            label="Dias de suspensão (descontados do salário e do DSR)" density="compact" />
          <v-combobox v-model="form.motivo" :items="motivos" label="Motivo" density="compact" />
          <v-textarea v-model="form.descricao" label="Descrição do fato (o que, quando, onde — objetivo, sem adjetivos)" rows="4" auto-grow density="compact" counter="2000" />
          <v-text-field v-model="form.testemunhas" label="Testemunhas (nomes)" density="compact" />
          <v-checkbox v-if="form.tipo !== 'Verbal'" v-model="form.recusouAssinar" label="Colaboradora se recusou a assinar (2 testemunhas assinam)" density="compact" hide-details />
          <div class="text-caption text-medium-emphasis mt-2">
            Cuidados: punir logo após o fato (demora = perdão tácito); uma punição por fato; proporcional à falta;
            não anotar na CTPS; suspensão máx. 30 dias.
          </div>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="dlg = false">Cancelar</v-btn>
          <v-btn color="primary" variant="flat" :loading="salvando" :disabled="!form.usuarioId" @click="salvar">Salvar</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'

const auth = useAuthStore()
const notif = useNotifStore()
const lista = ref<any[]>([])
const colaboradores = ref<any[]>([])
const filtroUsuario = ref<string | null>(null)
const empresa = ref<any>(null)
const hojeIso = () => new Date(Date.now() - new Date().getTimezoneOffset() * 60000).toISOString().slice(0, 10)
const fmtD = (s: string) => s ? s.slice(0, 10).split('-').reverse().join('/') : ''
const motivos = ['Atraso', 'Falta injustificada', 'Saída antecipada sem autorização', 'Uso de celular no atendimento',
  'Descumprimento de procedimento (caixa/estoque)', 'Diferença de caixa', 'Mau atendimento ao cliente', 'Desrespeito a colega/superior',
  'Uniforme/apresentação', 'Insubordinação', 'Outro']
const corTipo = (t: string) => t === 'Suspensao' ? 'error' : t === 'Escrita' ? 'orange-darken-2' : 'blue-grey'
const rotuloTipo = (a: any) => a.tipo === 'Suspensao' ? `Suspensão ${a.diasSuspensao}d` : a.tipo

const filtradas = computed(() => lista.value.filter(a => !filtroUsuario.value || a.usuarioId === filtroUsuario.value))
const resumo = computed(() => {
  const m = new Map<string, any>()
  for (const a of lista.value.filter(x => x.recente)) {
    const r = m.get(a.usuarioId) ?? { usuarioId: a.usuarioId, nome: a.nome, verbais: 0, escritas: 0, suspensoes: 0 }
    if (a.tipo === 'Verbal') r.verbais++; else if (a.tipo === 'Escrita') r.escritas++; else r.suspensoes++
    m.set(a.usuarioId, r)
  }
  return [...m.values()]
})

async function carregar() {
  try {
    const [a, c] = await Promise.all([
      api.get('/advertencias', { params: { empresaId: auth.empresaId } }),
      api.get('/advertencias/colaboradores', { params: { empresaId: auth.empresaId } }),
    ])
    lista.value = a.data
    colaboradores.value = c.data
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao carregar.') }
}

// ── form ──
const dlg = ref(false)
const salvando = ref(false)
const form = ref<any>(null)
const historico = computed(() => {
  if (!form.value?.usuarioId) return []
  const lim = new Date(); lim.setFullYear(lim.getFullYear() - 1)
  return lista.value.filter(a => a.usuarioId === form.value.usuarioId && a.id !== form.value.id && new Date(a.data) >= lim)
})
const sugestao = computed(() => {
  const h = historico.value
  if (h.some(a => a.tipo === 'Suspensao')) return 'Já houve suspensão: nova falta grave pode justificar justa causa — fale com o contador/advogado antes.'
  if (h.filter(a => a.tipo === 'Escrita').length >= 2) return 'Já tem 2+ escritas: a próxima medida costuma ser suspensão.'
  if (h.some(a => a.tipo === 'Escrita')) return 'Já tem escrita: considere nova escrita ou suspensão.'
  return 'Já recebeu verbal: a próxima costuma ser escrita.'
})
function novo() {
  form.value = { id: null, usuarioId: filtroUsuario.value, tipo: 'Escrita', data: hojeIso(), dataFato: hojeIso(), diasSuspensao: 1,
    motivo: '', descricao: '', testemunhas: '', recusouAssinar: false }
  dlg.value = true
}
function editar(a: any) {
  form.value = { id: a.id, usuarioId: a.usuarioId, tipo: a.tipo, data: a.data, dataFato: a.dataFato, diasSuspensao: a.diasSuspensao || 1,
    motivo: a.motivo, descricao: a.descricao, testemunhas: a.testemunhas ?? '', recusouAssinar: a.recusouAssinar }
  dlg.value = true
}
async function salvar() {
  salvando.value = true
  try {
    const f = form.value
    const body = { empresaId: auth.empresaId, usuarioId: f.usuarioId, data: f.data, dataFato: f.dataFato || null, tipo: f.tipo,
      diasSuspensao: Number(f.diasSuspensao) || 0, motivo: f.motivo || '', descricao: f.descricao || '', testemunhas: f.testemunhas,
      recusouAssinar: !!f.recusouAssinar }
    if (f.id) await api.put(`/advertencias/${f.id}`, body)
    else await api.post('/advertencias', body)
    notif.ok(f.tipo === 'Verbal' ? 'Advertência verbal registrada.' : 'Salvo. Imprima (🖨️), colha a assinatura e anexe a via assinada (⬆).')
    dlg.value = false
    await carregar()
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao salvar.') }
  finally { salvando.value = false }
}
async function excluir(a: any) {
  if (!confirm(`Excluir a advertência de ${a.nome} (${fmtD(a.data)})?`)) return
  try { await api.delete(`/advertencias/${a.id}`); await carregar() } catch { notif.erro('Erro ao excluir.') }
}

// ── anexo ──
const inputArq = ref<HTMLInputElement | null>(null)
let alvo: any = null
function escolherArquivo(a: any) { alvo = a; inputArq.value?.click() }
async function enviarArquivo(ev: Event) {
  const f = (ev.target as HTMLInputElement).files?.[0]
  ;(ev.target as HTMLInputElement).value = ''
  if (!f || !alvo) return
  const fd = new FormData(); fd.append('arquivo', f)
  try { await api.post(`/advertencias/${alvo.id}/assinada`, fd); notif.ok('Via assinada anexada.'); await carregar() }
  catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao enviar.') }
}
async function baixar(a: any) {
  try {
    const r = await api.get(`/advertencias/${a.id}/assinada`, { responseType: 'blob' })
    window.open(URL.createObjectURL(r.data), '_blank')
  } catch { notif.erro('Arquivo não encontrado.') }
}

// ── impressão ──
const esc = (s: any) => String(s ?? '').replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' } as any)[c])
function dataExtenso(iso: string) {
  const [y, m, d] = iso.split('-').map(Number)
  const meses = ['janeiro', 'fevereiro', 'março', 'abril', 'maio', 'junho', 'julho', 'agosto', 'setembro', 'outubro', 'novembro', 'dezembro']
  return `${d} de ${meses[m - 1]} de ${y}`
}
async function imprimir(a: any) {
  if (!empresa.value) {
    try { empresa.value = (await api.get('/advertencias/empresa', { params: { empresaId: auth.empresaId } })).data } catch { empresa.value = {} }
  }
  const e = empresa.value || {}
  const susp = a.tipo === 'Suspensao'
  const titulo = susp ? 'COMUNICADO DE SUSPENSÃO DISCIPLINAR' : 'ADVERTÊNCIA DISCIPLINAR'
  const inicio = new Date(a.data + 'T12:00'); inicio.setDate(inicio.getDate() + 1)
  const fimS = new Date(inicio); fimS.setDate(fimS.getDate() + (a.diasSuspensao || 1) - 1)
  const f = (d: Date) => d.toLocaleDateString('pt-BR')
  const corpo = susp
    ? `Comunicamos que, em razão do fato abaixo descrito, V.Sa. está <b>suspenso(a) por ${a.diasSuspensao} dia(s)</b>, de ${f(inicio)} a ${f(fimS)}, devendo retornar ao trabalho no dia seguinte ao término. Os dias de suspensão serão descontados de sua remuneração, inclusive o descanso semanal remunerado correspondente.`
    : `Pela presente, fica V.Sa. <b>advertido(a)</b> em razão do fato abaixo descrito, que contraria as normas da empresa e as obrigações do contrato de trabalho.`
  const html = `<!DOCTYPE html><html><head><meta charset="utf-8"><title>${titulo} - ${esc(a.nome)}</title>
<style>body{font-family:Arial,sans-serif;font-size:13px;line-height:1.55;margin:40px 56px;color:#111}
h1{font-size:17px;text-align:center;margin:18px 0 24px}.emp{text-align:center;font-size:12px}
.box{border:1px solid #999;padding:10px 12px;margin:12px 0;white-space:pre-wrap}.ass{display:flex;justify-content:space-between;gap:40px;margin-top:56px}
.ass div{flex:1;border-top:1px solid #111;text-align:center;padding-top:4px;font-size:12px}@media print{body{margin:20mm}}</style></head><body>
<div class="emp"><b>${esc(e.razaoSocial || e.nomeFantasia || 'EcoGranel')}</b>${e.cnpj ? ` — CNPJ ${esc(e.cnpj)}` : ''}</div>
<h1>${titulo}</h1>
<p><b>Colaborador(a):</b> ${esc(a.nome)}${a.cpf ? ` — CPF ${esc(a.cpf)}` : ''}<br><b>Cargo:</b> ${esc(a.cargo || '')}${a.loja ? ` — <b>Unidade:</b> ${esc(a.loja)}` : ''}</p>
<p>${corpo}</p>
<p><b>Motivo:</b> ${esc(a.motivo)}${a.dataFato ? ` — <b>Data do fato:</b> ${fmtD(a.dataFato)}` : ''}</p>
<div class="box">${esc(a.descricao)}</div>
<p>Esclarecemos que a reincidência poderá acarretar a aplicação de penalidades mais severas, inclusive a rescisão do contrato de trabalho por justa causa, nos termos do art. 482 da CLT.</p>
<p>${esc(a.loja || '')}${a.loja ? ', ' : ''}${dataExtenso(a.data)}.</p>
<div class="ass"><div>Empresa</div><div>Ciente — ${esc(a.nome)}</div></div>
<p style="margin-top:40px;font-size:12px">Em caso de recusa da assinatura pelo(a) colaborador(a), as testemunhas abaixo atestam que o documento foi lido e entregue:</p>
<div class="ass"><div>Testemunha 1 — nome/CPF</div><div>Testemunha 2 — nome/CPF</div></div>
<script>window.onload=()=>window.print()<\/script></body></html>`
  const w = window.open('', '_blank')
  if (!w) { notif.erro('Libere pop-ups para imprimir.'); return }
  w.document.write(html); w.document.close()
}

onMounted(carregar)
</script>
