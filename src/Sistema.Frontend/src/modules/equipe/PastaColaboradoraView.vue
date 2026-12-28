<template>
  <div class="pa-4">
    <div class="d-flex flex-wrap align-center ga-3 mb-2">
      <div>
        <div class="text-h5 font-weight-bold">Pasta da Colaboradora</div>
        <div class="text-caption text-medium-emphasis">Exames (ASO), documentos, uniforme/EPI, treinamentos e vale-transporte</div>
      </div>
    </div>
    <v-tabs v-model="aba" color="primary" class="mb-4">
      <v-tab value="pasta" prepend-icon="mdi-folder-account-outline">Pasta</v-tab>
      <v-tab value="vt" prepend-icon="mdi-bus">Vale-transporte</v-tab>
    </v-tabs>

    <!-- ═══ PASTA ═══ -->
    <div v-if="aba === 'pasta'">
      <v-autocomplete v-model="uid" :items="colaboradores" item-title="nome" item-value="id" label="Colaboradora" density="compact"
        style="max-width: 380px" @update:model-value="carregarPasta" />

      <template v-if="col && pasta">
        <v-card variant="outlined" class="pa-3 mb-4">
          <div class="d-flex flex-wrap align-center ga-4">
            <div>
              <div class="font-weight-bold">{{ col.nome }}</div>
              <div class="text-caption text-medium-emphasis">{{ col.cargo }} · {{ col.loja || 'sem loja' }} · admissão {{ fmtD(col.admissao) }}</div>
            </div>
            <v-spacer />
            <v-text-field v-model="ficha.dataNascimento" type="date" label="Nascimento" density="compact" hide-details style="max-width: 170px" />
            <v-checkbox v-model="ficha.usaValeTransporte" label="Usa vale-transporte" density="compact" hide-details />
            <v-text-field v-if="ficha.usaValeTransporte" v-model.number="ficha.valeTransporteDia" type="number" step="0.01" prefix="R$"
              label="Custo VT por dia (ida+volta)" density="compact" hide-details style="max-width: 200px" />
            <v-btn color="primary" variant="tonal" :loading="salvandoFicha" @click="salvarFicha">Salvar ficha</v-btn>
          </div>
        </v-card>

        <v-row>
          <v-col v-for="sec in secoes" :key="sec.tipo" cols="12" md="6">
            <v-card variant="outlined" class="h-100">
              <v-card-title class="d-flex align-center text-subtitle-1 font-weight-bold">
                <v-icon :icon="sec.icone" class="mr-2" color="primary" />{{ sec.titulo }}
                <v-spacer />
                <v-btn size="small" variant="tonal" prepend-icon="mdi-plus" @click="novoReg(sec.tipo)">Adicionar</v-btn>
              </v-card-title>
              <v-card-text>
                <template v-if="adm && sec.tipo === 'Documento'">
                  <div v-if="adm.aceitos.length" class="py-1 linha">
                    <div class="d-flex align-center ga-2">
                      <div class="flex-grow-1 text-body-2 font-weight-medium">Contrato e anexos da admissão
                        <span class="text-caption text-medium-emphasis">· aceitos em {{ fmtD(adm.aceitoEm) }}</span></div>
                      <v-btn size="small" variant="tonal" color="success" prepend-icon="mdi-eye" @click="abrirTermo('aceito')">Ver</v-btn>
                    </div>
                    <ul class="text-caption text-medium-emphasis pl-4"><li v-for="t in adm.aceitos" :key="t">{{ t }}</li></ul>
                  </div>
                  <div v-if="adm.valeTransporte" class="d-flex align-center ga-2 py-1 linha">
                    <div class="flex-grow-1 text-body-2 font-weight-medium">Declaração de vale-transporte</div>
                    <v-btn size="small" variant="tonal" color="success" prepend-icon="mdi-eye" @click="abrirTermo('vt')">Ver</v-btn>
                  </div>
                  <div v-if="adm.imprimir.length" class="py-1 linha">
                    <div class="text-caption text-medium-emphasis">Para assinar no papel: imprima, colha a assinatura e anexe em Adicionar.</div>
                    <v-btn v-for="d in adm.imprimir" :key="d.chave" size="small" variant="text" prepend-icon="mdi-printer" class="text-none"
                      @click="abrirTermo(d.chave)">{{ d.titulo }}</v-btn>
                  </div>
                </template>
                <div v-if="sec.tipo === 'ASO' && asosAdm.length" class="py-1 linha">
                  <div v-for="a in asosAdm" :key="a.id" class="d-flex align-center ga-2">
                    <div class="flex-grow-1 text-body-2 font-weight-medium">ASO enviado na admissão
                      <span v-if="adm.exameData" class="text-caption text-medium-emphasis">· exame em {{ fmtD(adm.exameData) }}</span></div>
                    <v-btn size="small" variant="tonal" color="success" prepend-icon="mdi-eye" @click="abrirArquivoAdm(a)">Ver</v-btn>
                  </div>
                </div>
                <div v-if="!regsDe(sec.tipo).length && !(adm && sec.tipo === 'Documento') && !(asosAdm.length && sec.tipo === 'ASO')" class="text-caption text-disabled">{{ sec.vazio }}</div>
                <div v-for="r in regsDe(sec.tipo)" :key="r.id" class="d-flex align-center ga-2 py-1" style="border-bottom: 1px solid rgba(0,0,0,.06)">
                  <div class="flex-grow-1">
                    <div class="text-body-2 font-weight-medium">{{ r.subtipo }} <span class="text-caption text-medium-emphasis">· {{ fmtD(r.data) }}</span></div>
                    <div v-if="r.descricao" class="text-caption text-medium-emphasis" style="white-space: pre-wrap">{{ r.descricao }}</div>
                    <v-chip v-if="r.validade" size="x-small" :color="corValidade(r.validade)" variant="tonal">
                      {{ r.validade < hojeIso ? 'venceu' : 'vale até' }} {{ fmtD(r.validade) }}
                    </v-chip>
                  </div>
                  <v-btn v-if="r.temArquivo" icon="mdi-paperclip" size="x-small" variant="text" color="success" :title="r.arquivoNome" @click="baixar(r)" />
                  <v-btn icon="mdi-upload" size="x-small" variant="text" title="Anexar arquivo" @click="escolherArquivo(r)" />
                  <v-btn v-if="r.tipo === 'Entrega'" icon="mdi-printer" size="x-small" variant="text" title="Imprimir termo de entrega" @click="imprimirTermo(r)" />
                  <v-btn icon="mdi-pencil" size="x-small" variant="text" @click="editarReg(r)" />
                  <v-btn icon="mdi-delete" size="x-small" variant="text" color="error" @click="excluirReg(r)" />
                </div>
              </v-card-text>
            </v-card>
          </v-col>
          <v-col v-if="adm" cols="12">
            <v-card variant="outlined">
              <v-card-title class="d-flex flex-wrap align-center text-subtitle-1 font-weight-bold">
                <v-icon icon="mdi-card-account-details-outline" class="mr-2" color="primary" />Documentos pessoais (enviados na admissão)
                <v-spacer />
                <v-btn size="small" variant="tonal" prepend-icon="mdi-file-account-outline" @click="abrirTermo('ficha')">Ficha de admissão</v-btn>
              </v-card-title>
              <v-card-text>
                <div v-if="!pessoaisAdm.length" class="text-caption text-disabled">Nenhum documento enviado.</div>
                <v-btn v-for="a in pessoaisAdm" :key="a.id" size="small" variant="tonal" class="text-none mr-2 mb-2" prepend-icon="mdi-paperclip"
                  :title="a.nomeOriginal" @click="abrirArquivoAdm(a)">{{ a.tipo }}</v-btn>
              </v-card-text>
            </v-card>
          </v-col>
        </v-row>
      </template>
      <v-alert v-else type="info" variant="tonal" class="mt-2">Escolha a colaboradora para abrir a pasta.</v-alert>
    </div>

    <!-- ═══ VALE-TRANSPORTE ═══ -->
    <div v-if="aba === 'vt'">
      <div class="d-flex flex-wrap align-center ga-3 mb-3">
        <v-text-field v-model="mesVt" type="month" label="Mês" density="compact" hide-details style="max-width: 180px" @update:model-value="carregarVt" />
        <div class="text-caption text-medium-emphasis">
          Desconto da colaboradora = menor valor entre 6% do salário e o custo do VT. Dias = dias de trabalho na escala (sem escala, 22).
          Quem usa VT e o custo diário se configuram na Pasta.
        </div>
      </div>
      <v-card variant="outlined">
        <v-table density="comfortable">
          <thead><tr><th>Colaboradora</th><th>Loja</th><th class="text-right">Salário</th><th class="text-right">VT/dia</th><th class="text-right">Dias</th>
            <th class="text-right">Custo VT</th><th class="text-right">Desconto (até 6%)</th><th class="text-right">Empresa paga</th></tr></thead>
          <tbody>
            <tr v-for="l in vt.linhas" :key="l.usuarioId">
              <td>{{ l.nome }}</td><td>{{ l.loja || '—' }}</td><td class="text-right">{{ brl(l.salario) }}</td>
              <td class="text-right">{{ brl(l.valorDia) }}</td>
              <td class="text-right">{{ l.dias }}<span v-if="!l.diasDaEscala" class="text-caption text-medium-emphasis"> (padrão)</span></td>
              <td class="text-right">{{ brl(l.custo) }}</td><td class="text-right">{{ brl(l.desconto) }}</td>
              <td class="text-right font-weight-bold">{{ brl(l.empresa) }}</td>
            </tr>
            <tr v-if="!vt.linhas?.length"><td colspan="8" class="text-center text-medium-emphasis pa-4">Ninguém marcado com vale-transporte.</td></tr>
          </tbody>
          <tfoot v-if="vt.linhas?.length">
            <tr class="font-weight-bold"><td colspan="5">Total</td><td class="text-right">{{ brl(vt.total.custo) }}</td>
              <td class="text-right">{{ brl(vt.total.desconto) }}</td><td class="text-right">{{ brl(vt.total.empresa) }}</td></tr>
          </tfoot>
        </v-table>
      </v-card>
    </div>

    <input ref="inputArq" type="file" accept="image/*,application/pdf" style="display:none" @change="enviarArquivo" />

    <v-dialog v-model="dlg" max-width="520">
      <v-card v-if="form">
        <v-card-title>{{ form.id ? 'Editar' : 'Adicionar' }} — {{ secao(form.tipo)?.titulo }}</v-card-title>
        <v-card-text>
          <v-combobox v-model="form.subtipo" :items="secao(form.tipo)?.opcoes" :label="secao(form.tipo)?.rotulo" density="compact"
            @update:model-value="sugerirValidade" />
          <v-row dense>
            <v-col cols="6"><v-text-field v-model="form.data" type="date" label="Data" density="compact" @update:model-value="sugerirValidade" /></v-col>
            <v-col v-if="form.tipo === 'ASO' || form.tipo === 'Treinamento'" cols="6">
              <v-text-field v-model="form.validade" type="date" :label="form.tipo === 'ASO' ? 'Próximo exame' : 'Validade'" density="compact" clearable />
            </v-col>
          </v-row>
          <v-textarea v-model="form.descricao" :label="secao(form.tipo)?.descricao" rows="3" auto-grow density="compact" />
          <div v-if="form.tipo === 'ASO'" class="text-caption text-medium-emphasis">
            ASO periódico: em geral a cada 12 meses (o médico define no PCMSO). Demissional: até 10 dias após o desligamento.
          </div>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="dlg = false">Cancelar</v-btn>
          <v-btn color="primary" variant="flat" :loading="salvando" @click="salvarReg">Salvar</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted, watch } from 'vue'
import { useRoute } from 'vue-router'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'

const auth = useAuthStore()
const notif = useNotifStore()
const route = useRoute()
const aba = ref(route.query.aba === 'vt' ? 'vt' : 'pasta')
const colaboradores = ref<any[]>([])
const uid = ref<string | null>((route.query.u as string) || null)
const pasta = ref<any>(null)
const ficha = ref<any>({ dataNascimento: '', usaValeTransporte: false, valeTransporteDia: 0 })
const col = computed(() => colaboradores.value.find(c => c.id === uid.value))
const hoje = new Date(Date.now() - new Date().getTimezoneOffset() * 60000)
const hojeIso = hoje.toISOString().slice(0, 10)
const fmtD = (s: string) => s ? s.slice(0, 10).split('-').reverse().join('/') : ''
const brl = (v: number) => (v ?? 0).toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' })
const corValidade = (v: string) => {
  const d = (new Date(v).getTime() - hoje.getTime()) / 86400000
  return d < 0 ? 'error' : d <= 30 ? 'orange-darken-2' : 'success'
}

const secoes = [
  { tipo: 'ASO', titulo: 'Exames médicos (ASO)', icone: 'mdi-stethoscope', rotulo: 'Tipo de exame', vazio: 'Nenhum exame registrado.',
    opcoes: ['Admissional', 'Periódico', 'Retorno ao trabalho', 'Mudança de função', 'Demissional'], descricao: 'Resultado / clínica / observações' },
  { tipo: 'Documento', titulo: 'Documentos assinados', icone: 'mdi-file-sign', rotulo: 'Documento', vazio: 'Nenhum documento anexado.',
    opcoes: ['Contrato de trabalho', 'Prorrogação da experiência', 'Aviso de férias', 'Recibo de férias', 'Acordo de banco de horas',
      'Termo de rescisão (TRCT)', 'Aviso prévio', 'Declaração de vale-transporte', 'Outro'], descricao: 'Observações' },
  { tipo: 'Entrega', titulo: 'Uniforme e EPI entregues', icone: 'mdi-tshirt-crew-outline', rotulo: 'Tipo', vazio: 'Nenhuma entrega registrada.',
    opcoes: ['Uniforme', 'EPI', 'Crachá', 'Chave', 'Outro'], descricao: 'Itens e quantidades (ex.: 2 camisetas M, 1 avental, 1 touca)' },
  { tipo: 'Treinamento', titulo: 'Treinamentos', icone: 'mdi-school-outline', rotulo: 'Treinamento', vazio: 'Nenhum treinamento registrado.',
    opcoes: ['Boas práticas de manipulação de alimentos', 'Operação de caixa / PDV', 'Atendimento ao cliente', 'Fracionamento e pesagem (granel)',
      'Validade e FEFO', 'Integração (procedimentos da loja)'], descricao: 'Carga horária / quem ministrou / observações' },
]
const secao = (t: string) => secoes.find(s => s.tipo === t)
const adm = computed(() => pasta.value?.admissao ?? null)
const asosAdm = computed<any[]>(() => (adm.value?.arquivos ?? []).filter((a: any) => a.aso))
const pessoaisAdm = computed<any[]>(() => (adm.value?.arquivos ?? []).filter((a: any) => !a.aso))
// Abre a aba antes de buscar, senão o navegador bloqueia como pop-up
async function abrirNaAba(url: string, tipo?: string) {
  const w = window.open('', '_blank')
  if (!w) { notif.erro('Libere pop-ups para ver o documento.'); return }
  try {
    const r = await api.get(url, { responseType: 'blob' })
    w.location.href = URL.createObjectURL(tipo ? new Blob([r.data], { type: tipo }) : r.data)
  } catch { w.close(); notif.erro('Documento não encontrado.') }
}
const abrirTermo = (chave: string) => abrirNaAba(`/admissao/${adm.value.id}/documento/${chave}`, 'text/html;charset=utf-8')
const abrirArquivoAdm = (a: any) => abrirNaAba(`/admissao/documentos/${a.id}/arquivo`)
const regsDe = (t: string) => (pasta.value?.registros ?? []).filter((r: any) => r.tipo === t)

async function carregarColaboradores() {
  try { colaboradores.value = (await api.get('/rh-pasta/colaboradores', { params: { empresaId: auth.empresaId } })).data }
  catch { notif.erro('Erro ao carregar colaboradoras.') }
}
async function carregarPasta() {
  pasta.value = null
  if (!uid.value) return
  try {
    pasta.value = (await api.get(`/rh-pasta/${uid.value}`, { params: { empresaId: auth.empresaId } })).data
    ficha.value = { ...pasta.value.ficha, dataNascimento: pasta.value.ficha.dataNascimento ?? '' }
  } catch { notif.erro('Erro ao abrir a pasta.') }
}
const salvandoFicha = ref(false)
async function salvarFicha() {
  salvandoFicha.value = true
  try {
    await api.put(`/rh-pasta/${uid.value}/ficha`, { empresaId: auth.empresaId, dataNascimento: ficha.value.dataNascimento || null,
      usaValeTransporte: !!ficha.value.usaValeTransporte, valeTransporteDia: Number(ficha.value.valeTransporteDia) || 0 })
    notif.ok('Ficha salva.')
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao salvar.') }
  finally { salvandoFicha.value = false }
}

// ── registros ──
const dlg = ref(false)
const salvando = ref(false)
const form = ref<any>(null)
function novoReg(tipo: string) {
  form.value = { id: null, tipo, subtipo: '', data: hojeIso, validade: '', descricao: '' }
  dlg.value = true
}
function editarReg(r: any) {
  form.value = { id: r.id, tipo: r.tipo, subtipo: r.subtipo, data: r.data, validade: r.validade ?? '', descricao: r.descricao ?? '', editando: true }
  dlg.value = true
}
function sugerirValidade() {
  const f = form.value
  if (!f || f.editando || !f.data) return
  const mais = (meses: number) => { const d = new Date(f.data + 'T12:00'); d.setMonth(d.getMonth() + meses); return d.toISOString().slice(0, 10) }
  if (f.tipo === 'ASO') f.validade = f.subtipo === 'Demissional' ? '' : mais(12)
  if (f.tipo === 'Treinamento' && /boas práticas/i.test(f.subtipo || '')) f.validade = mais(12)
}
async function salvarReg() {
  salvando.value = true
  try {
    const f = form.value
    const body = { empresaId: auth.empresaId, usuarioId: uid.value, tipo: f.tipo, subtipo: f.subtipo || '', data: f.data,
      validade: f.validade || null, descricao: f.descricao }
    if (f.id) await api.put(`/rh-pasta/registros/${f.id}`, body)
    else await api.post('/rh-pasta/registros', body)
    dlg.value = false
    await carregarPasta()
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao salvar.') }
  finally { salvando.value = false }
}
async function excluirReg(r: any) {
  if (!confirm(`Excluir "${r.subtipo}" de ${fmtD(r.data)}?`)) return
  try { await api.delete(`/rh-pasta/registros/${r.id}`); await carregarPasta() } catch { notif.erro('Erro ao excluir.') }
}
const inputArq = ref<HTMLInputElement | null>(null)
let alvo: any = null
function escolherArquivo(r: any) { alvo = r; inputArq.value?.click() }
async function enviarArquivo(ev: Event) {
  const f = (ev.target as HTMLInputElement).files?.[0]
  ;(ev.target as HTMLInputElement).value = ''
  if (!f || !alvo) return
  const fd = new FormData(); fd.append('arquivo', f)
  try { await api.post(`/rh-pasta/registros/${alvo.id}/arquivo`, fd); notif.ok('Arquivo anexado.'); await carregarPasta() }
  catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao enviar.') }
}
async function baixar(r: any) {
  try { const x = await api.get(`/rh-pasta/registros/${r.id}/arquivo`, { responseType: 'blob' }); window.open(URL.createObjectURL(x.data), '_blank') }
  catch { notif.erro('Arquivo não encontrado.') }
}

// ── termo de entrega (uniforme/EPI) ──
const esc = (s: any) => String(s ?? '').replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' } as any)[c])
async function imprimirTermo(r: any) {
  let e: any = {}
  try { e = (await api.get('/rh-pasta/empresa', { params: { empresaId: auth.empresaId } })).data ?? {} } catch { /* segue sem */ }
  const c = col.value
  const epi = r.subtipo === 'EPI'
  const html = `<!DOCTYPE html><html><head><meta charset="utf-8"><title>Termo de entrega - ${esc(c.nome)}</title>
<style>body{font-family:Arial,sans-serif;font-size:13px;line-height:1.55;margin:40px 56px;color:#111}h1{font-size:16px;text-align:center;margin:18px 0 22px}
.emp{text-align:center;font-size:12px}.box{border:1px solid #999;padding:10px 12px;margin:12px 0;white-space:pre-wrap}
.ass{display:flex;justify-content:space-between;gap:40px;margin-top:56px}.ass div{flex:1;border-top:1px solid #111;text-align:center;padding-top:4px;font-size:12px}</style></head><body>
<div class="emp"><b>${esc(e.razaoSocial || e.nomeFantasia || 'EcoGranel')}</b>${e.cnpj ? ` — CNPJ ${esc(e.cnpj)}` : ''}</div>
<h1>TERMO DE RECEBIMENTO DE ${epi ? 'EQUIPAMENTO DE PROTEÇÃO INDIVIDUAL (EPI)' : esc(r.subtipo.toUpperCase())}</h1>
<p><b>Colaborador(a):</b> ${esc(c.nome)}${c.cpf ? ` — CPF ${esc(c.cpf)}` : ''}<br><b>Cargo:</b> ${esc(c.cargo || '')}${c.loja ? ` — <b>Unidade:</b> ${esc(c.loja)}` : ''}</p>
<p>Declaro que recebi da empresa, nesta data, gratuitamente e em perfeito estado, os itens abaixo:</p>
<div class="box">${esc(r.descricao || r.subtipo)}</div>
<p>Comprometo-me a: usá-los apenas para o trabalho${epi ? ', durante toda a atividade em que forem exigidos (NR-6)' : ''}; zelar pela sua guarda e conservação;
comunicar qualquer dano ou extravio; e devolvê-los ao término do contrato ou quando solicitado. Estou ciente de que o extravio ou dano
causado por mau uso ou dolo poderá ser descontado, nos termos do art. 462, §1º, da CLT${epi ? ', e de que a recusa injustificada ao uso do EPI constitui falta (art. 158 da CLT)' : ''}.</p>
<p>Data da entrega: ${fmtD(r.data)}</p>
<div class="ass"><div>Empresa</div><div>${esc(c.nome)}</div></div>
<script>window.onload=()=>window.print()<\/script></body></html>`
  const w = window.open('', '_blank')
  if (!w) { notif.erro('Libere pop-ups para imprimir.'); return }
  w.document.write(html); w.document.close()
}

// ── VT ──
const mesVt = ref(hojeIso.slice(0, 7))
const vt = ref<any>({ linhas: [], total: {} })
async function carregarVt() {
  const [a, m] = mesVt.value.split('-').map(Number)
  try { vt.value = (await api.get('/rh-pasta/vale-transporte', { params: { empresaId: auth.empresaId, ano: a, mes: m } })).data }
  catch { notif.erro('Erro ao calcular o VT.') }
}

watch(aba, a => { if (a === 'vt') carregarVt() })
onMounted(async () => { await carregarColaboradores(); if (uid.value) await carregarPasta(); carregarVt() })
</script>

<style scoped>
.linha { border-bottom: 1px solid rgba(0, 0, 0, .06); }
</style>
