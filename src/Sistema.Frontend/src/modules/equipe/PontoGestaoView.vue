<template>
  <div class="pa-4">
    <div class="d-flex flex-wrap align-center ga-3 mb-2">
      <div>
        <div class="text-h5 font-weight-bold">Ponto</div>
        <div class="text-caption text-medium-emphasis">Marcação no computador da loja com PIN + foto · original nunca é alterado · ajuste só com aprovação · espelho conferido por ela</div>
      </div>
      <v-spacer />
      <v-btn variant="tonal" prepend-icon="mdi-monitor-account" to="/ponto">Abrir terminal de ponto</v-btn>
    </div>
    <v-tabs v-model="aba" color="primary" class="mb-4">
      <v-tab value="mes" prepend-icon="mdi-calendar-month">Mês</v-tab>
      <v-tab value="ajustes" prepend-icon="mdi-pencil-clock">Ajustes <v-badge v-if="pendGestor" :content="pendGestor" color="error" inline /></v-tab>
      <v-tab value="folha" prepend-icon="mdi-calculator-variant">Resumo p/ folha</v-tab>
      <v-tab value="config" prepend-icon="mdi-cog">Terminais e PIN</v-tab>
    </v-tabs>

    <!-- ═══ MÊS ═══ -->
    <template v-if="aba === 'mes'">
      <div class="d-flex flex-wrap align-center ga-3 mb-3">
        <v-text-field v-model="mes" type="month" label="Mês" density="compact" hide-details style="max-width: 180px" @update:model-value="carregarMes" />
        <v-btn variant="text" prepend-icon="mdi-shield-check" @click="verificar">Verificar integridade</v-btn>
        <span v-if="integridade" :class="integridade.integro ? 'text-success' : 'text-error'" class="text-body-2">
          {{ integridade.integro ? `✔ ${integridade.total} marcações íntegras — nenhuma alterada ou apagada` : `✖ ${integridade.quebras} quebra(s) na corrente!` }}
        </span>
      </div>
      <v-expansion-panels variant="accordion">
        <v-expansion-panel v-for="c in periodo" :key="c.usuarioId">
          <v-expansion-panel-title>
            <div class="d-flex flex-wrap align-center ga-3 w-100">
              <b>{{ c.nome }}</b>
              <v-chip size="small" variant="tonal">{{ hm(c.totalTrabalhado) }} de {{ hm(c.totalPrevisto) }}</v-chip>
              <v-chip v-if="problemas(c)" size="small" color="orange-darken-2" variant="tonal">{{ problemas(c) }} dia(s) com pendência</v-chip>
              <v-chip v-if="!c.temPin" size="small" color="error" variant="tonal">sem PIN</v-chip>
              <v-chip v-if="c.aceite" size="small" :color="c.aceite.concordou ? 'success' : 'error'" variant="tonal">
                {{ c.aceite.concordou ? `Espelho aceito ${c.aceite.em}` : 'Espelho CONTESTADO' }}
              </v-chip>
            </div>
          </v-expansion-panel-title>
          <v-expansion-panel-text>
            <v-alert v-if="c.aceite && !c.aceite.concordou" type="error" variant="tonal" density="compact" class="mb-2">“{{ c.aceite.comentario }}”</v-alert>
            <div class="d-flex mb-2"><v-spacer /><v-btn size="small" variant="tonal" prepend-icon="mdi-printer" @click="imprimirEspelho(c)">Imprimir espelho</v-btn></div>
            <v-table density="compact">
              <thead><tr><th>Dia</th><th>Escala</th><th>Marcações</th><th class="text-right">Trabalhado</th><th class="text-right">Previsto</th><th>Obs.</th><th /></tr></thead>
              <tbody>
                <tr v-for="d in c.dias" :key="d.data" :class="d.obs.some((o: string) => o !== 'com ajuste') ? 'bg-orange-lighten-5' : ''">
                  <td>{{ fmtD(d.data) }} {{ d.diaSemana }}</td><td>{{ d.escala ?? '—' }}</td>
                  <td>{{ d.marcacoes.join('  ') || '—' }}</td>
                  <td class="text-right">{{ hm(d.trabalhado) }}</td><td class="text-right">{{ d.previsto ? hm(d.previsto) : '' }}</td>
                  <td class="text-caption">{{ d.obs.join(', ') }}</td>
                  <td class="text-right"><v-btn size="x-small" variant="text" icon="mdi-magnify" @click="abrirDia(c, d.data)" /></td>
                </tr>
              </tbody>
            </v-table>
          </v-expansion-panel-text>
        </v-expansion-panel>
      </v-expansion-panels>
      <v-alert v-if="!periodo.length" type="info" variant="tonal">Nenhuma colaboradora com ponto neste mês.</v-alert>
    </template>

    <!-- ═══ AJUSTES ═══ -->
    <v-card v-if="aba === 'ajustes'" variant="outlined">
      <v-table density="comfortable">
        <thead><tr><th>Dia</th><th>Colaboradora</th><th>Ajuste</th><th>Motivo</th><th>Pedido por</th><th>Situação</th><th class="text-right" /></tr></thead>
        <tbody>
          <tr v-for="a in ajustes" :key="a.id">
            <td>{{ fmtD(a.data) }}</td><td>{{ a.nome }}</td>
            <td>{{ a.tipo === 'Incluir' ? `Incluir ${a.hora}` : `Desconsiderar ${a.hora}` }}</td>
            <td class="text-caption" style="max-width: 280px">{{ a.justificativa }}</td>
            <td class="text-caption">{{ a.solicitanteNome }} ({{ a.solicitadoPor }})</td>
            <td>
              <v-chip size="small" :color="a.status === 'Aprovado' ? 'success' : a.status === 'Recusado' ? 'error' : 'warning'" variant="tonal">{{ a.status }}</v-chip>
              <div v-if="a.aguardando" class="text-caption text-medium-emphasis">aguarda: {{ a.aguardando }}</div>
              <div v-else-if="a.respondidoPor" class="text-caption text-medium-emphasis">{{ a.respondidoPor }}</div>
            </td>
            <td class="text-right text-no-wrap">
              <template v-if="a.status === 'Pendente' && a.solicitadoPor === 'Colaboradora'">
                <v-btn size="small" color="success" variant="flat" @click="responder(a, true)">Aprovar</v-btn>
                <v-btn size="small" color="error" variant="text" @click="responder(a, false)">Recusar</v-btn>
              </template>
              <v-btn v-else-if="a.status === 'Pendente'" size="small" variant="text" @click="cancelarAjuste(a)">Cancelar</v-btn>
            </td>
          </tr>
          <tr v-if="!ajustes.length"><td colspan="7" class="text-center text-medium-emphasis pa-4">Nenhum ajuste.</td></tr>
        </tbody>
      </v-table>
    </v-card>

    <!-- ═══ CONFIG ═══ -->
    <PontoFolhaResumo v-if="aba === 'folha'" />

    <template v-if="aba === 'config'">
      <v-card variant="outlined" class="pa-4 mb-4">
        <div class="text-subtitle-1 font-weight-bold mb-1">Este computador</div>
        <div v-if="tokenLocal" class="text-body-2 mb-2 text-success">✔ Este computador está autorizado para ponto.</div>
        <div v-else class="text-body-2 mb-2">Abra esta tela <b>no computador da loja</b> e autorize. Só computadores autorizados registram ponto.</div>
        <div class="d-flex flex-wrap ga-2 align-center">
          <v-select v-model="novoTerm.localEstoqueId" :items="lojas" item-title="nome" item-value="id" label="Loja" density="compact" hide-details style="max-width: 240px" />
          <v-text-field v-model="novoTerm.nome" label="Nome (ex.: Caixa 1)" density="compact" hide-details style="max-width: 220px" />
          <v-btn color="primary" variant="flat" :disabled="!novoTerm.localEstoqueId" @click="autorizar">Autorizar este computador</v-btn>
        </div>
      </v-card>
      <v-card variant="outlined" class="mb-4">
        <v-card-title class="text-subtitle-1 font-weight-bold">Computadores autorizados</v-card-title>
        <v-table density="compact">
          <tbody>
            <tr v-for="t in terminais" :key="t.id"><td>{{ t.nome }}</td><td>{{ t.loja }}</td><td class="text-caption">por {{ t.autorizadoPor }} em {{ t.criadoEm }}</td>
              <td class="text-right"><v-btn size="small" variant="text" color="error" @click="desativar(t)">Desautorizar</v-btn></td></tr>
            <tr v-if="!terminais.length"><td class="text-medium-emphasis pa-3">Nenhum ainda.</td></tr>
          </tbody>
        </v-table>
      </v-card>
      <v-card variant="outlined">
        <v-card-title class="text-subtitle-1 font-weight-bold">PIN das colaboradoras</v-card-title>
        <v-card-text>
          <div class="text-caption text-medium-emphasis mb-2">Peça para ELA digitar o PIN (4 a 6 números) — ninguém mais deve saber. Para trocar, é só cadastrar de novo.</div>
          <div class="d-flex flex-wrap ga-2 align-center">
            <v-autocomplete v-model="pinForm.usuarioId" :items="periodo.length ? periodo.map((p: any) => ({ id: p.usuarioId, nome: p.nome })) : []"
              item-title="nome" item-value="id" label="Colaboradora" density="compact" hide-details style="max-width: 300px" />
            <v-text-field v-model="pinForm.pin" type="password" label="PIN" maxlength="6" density="compact" hide-details style="max-width: 140px" />
            <v-btn color="primary" variant="flat" :disabled="!pinForm.usuarioId || !/^\d{4,6}$/.test(pinForm.pin)" @click="salvarPin">Salvar PIN</v-btn>
          </div>
        </v-card-text>
      </v-card>
    </template>

    <!-- detalhe do dia -->
    <v-dialog v-model="dlgDia" max-width="720">
      <v-card v-if="dia">
        <v-card-title>{{ dia.nome }} — {{ fmtD(dia.data) }}</v-card-title>
        <v-card-text>
          <div class="d-flex flex-wrap ga-3 mb-3">
            <v-card v-for="m in dia.marcacoes" :key="m.id" variant="outlined" width="200" :class="m.desconsiderada ? 'opacity-50' : ''">
              <v-img :src="fotos[m.id]" height="140" cover class="bg-grey-lighten-3" />
              <div class="pa-2 text-body-2">
                <b>{{ m.hora }}</b> <span class="text-caption">{{ m.codigo }}</span>
                <div class="text-caption text-medium-emphasis">{{ m.terminal }}<span v-if="m.desconsiderada"> · desconsiderada</span></div>
                <v-btn v-if="!m.desconsiderada" size="x-small" variant="text" color="error" @click="ajusteForm = { tipo: 'Desconsiderar', marcacaoId: m.id, hora: m.hora, justificativa: '' }">Desconsiderar…</v-btn>
              </div>
            </v-card>
            <div v-if="!dia.marcacoes.length" class="text-medium-emphasis">Nenhuma marcação neste dia.</div>
          </div>
          <div v-for="a in dia.ajustes" :key="a.id" class="text-caption">
            Ajuste: {{ a.tipo }} {{ a.hora }} — {{ a.justificativa }} — <b>{{ a.status }}</b> ({{ a.solicitanteNome }}{{ a.respondidoPor ? ` → ${a.respondidoPor}` : '' }})
          </div>
          <v-divider class="my-3" />
          <div v-if="!ajusteForm" class="d-flex ga-2">
            <v-btn size="small" variant="tonal" prepend-icon="mdi-clock-plus-outline" @click="ajusteForm = { tipo: 'Incluir', hora: '', justificativa: '' }">Incluir marcação esquecida</v-btn>
          </div>
          <div v-else>
            <div class="text-body-2 mb-1">
              {{ ajusteForm.tipo === 'Incluir' ? 'Incluir marcação' : `Desconsiderar a marcação das ${ajusteForm.hora}` }} —
              <b>só vale depois que ela concordar no terminal de ponto.</b>
            </div>
            <div class="d-flex ga-2">
              <v-text-field v-if="ajusteForm.tipo === 'Incluir'" v-model="ajusteForm.hora" type="time" label="Hora" density="compact" hide-details style="max-width: 130px" />
              <v-text-field v-model="ajusteForm.justificativa" label="Justificativa" density="compact" hide-details />
              <v-btn color="primary" variant="flat" @click="pedirAjuste">Pedir</v-btn>
              <v-btn variant="text" @click="ajusteForm = null">Cancelar</v-btn>
            </div>
          </div>
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="dlgDia = false">Fechar</v-btn></v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>

<script setup lang="ts">
import PontoFolhaResumo from './PontoFolhaResumo.vue'
import { ref, computed, watch, onMounted } from 'vue'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'

const auth = useAuthStore()
const notif = useNotifStore()
const aba = ref('mes')
const hojeIso = new Date(Date.now() - new Date().getTimezoneOffset() * 60000).toISOString().slice(0, 10)
const mes = ref(hojeIso.slice(0, 7))
const periodo = ref<any[]>([])
const ajustes = ref<any[]>([])
const terminais = ref<any[]>([])
const lojas = ref<any[]>([])
const integridade = ref<any>(null)
const tokenLocal = ref(localStorage.getItem('pontoTerminal'))
const fmtD = (s: string) => s ? s.slice(0, 10).split('-').reverse().join('/') : ''
const hm = (m: number) => `${Math.floor((m ?? 0) / 60)}h${String((m ?? 0) % 60).padStart(2, '0')}`
const problemas = (c: any) => c.dias.filter((d: any) => d.obs.some((o: string) => o !== 'com ajuste')).length
const pendGestor = computed(() => ajustes.value.filter(a => a.status === 'Pendente' && a.solicitadoPor === 'Colaboradora').length)
const erroMsg = (e: any, p: string) => notif.erro(e?.response?.data?.mensagem ?? p)

async function carregarMes() {
  const [a, m] = mes.value.split('-').map(Number)
  try { periodo.value = (await api.get('/ponto/periodo', { params: { empresaId: auth.empresaId, ano: a, mes: m } })).data }
  catch (e) { erroMsg(e, 'Erro ao carregar.') }
}
async function carregarAjustes() {
  try { ajustes.value = (await api.get('/ponto/ajustes', { params: { empresaId: auth.empresaId } })).data } catch { /* */ }
}
async function carregarConfig() {
  try {
    terminais.value = (await api.get('/ponto/terminais', { params: { empresaId: auth.empresaId } })).data
    if (!lojas.value.length) lojas.value = (await api.get('/locais-estoque', { params: { empresaId: auth.empresaId } })).data?.filter?.((l: any) => l.ativo !== false) ?? []
  } catch { /* */ }
}
watch(aba, a => { if (a === 'ajustes') carregarAjustes(); if (a === 'config') carregarConfig() })

async function verificar() {
  try { integridade.value = (await api.get('/ponto/verificar', { params: { empresaId: auth.empresaId } })).data } catch (e) { erroMsg(e, 'Erro.') }
}

// dia
const dlgDia = ref(false)
const dia = ref<any>(null)
const fotos = ref<Record<string, string>>({})
const ajusteForm = ref<any>(null)
async function abrirDia(c: any, data: string) {
  try {
    const r = (await api.get('/ponto/dia', { params: { empresaId: auth.empresaId, usuarioId: c.usuarioId, data } })).data
    dia.value = { ...r, nome: c.nome, usuarioId: c.usuarioId, data }
    ajusteForm.value = null; dlgDia.value = true
    for (const m of r.marcacoes) {
      api.get(`/ponto/foto/${m.id}`, { responseType: 'blob' }).then(x => { fotos.value = { ...fotos.value, [m.id]: URL.createObjectURL(x.data) } }).catch(() => {})
    }
  } catch (e) { erroMsg(e, 'Erro ao abrir o dia.') }
}
async function pedirAjuste() {
  const f = ajusteForm.value
  try {
    await api.post('/ponto/ajustes', { empresaId: auth.empresaId, usuarioId: dia.value.usuarioId, data: dia.value.data, tipo: f.tipo,
      hora: f.tipo === 'Incluir' ? f.hora : null, marcacaoId: f.marcacaoId ?? null, justificativa: f.justificativa })
    notif.ok('Ajuste pedido. Ela confirma no terminal de ponto na próxima marcação.')
    dlgDia.value = false; carregarMes()
  } catch (e) { erroMsg(e, 'Erro ao pedir ajuste.') }
}
async function responder(a: any, aprovar: boolean) {
  try { await api.post(`/ponto/ajustes/${a.id}/responder`, null, { params: { aprovar } }); carregarAjustes() } catch (e) { erroMsg(e, 'Erro.') }
}
async function cancelarAjuste(a: any) {
  if (!confirm('Cancelar este pedido de ajuste?')) return
  try { await api.delete(`/ponto/ajustes/${a.id}`); carregarAjustes() } catch (e) { erroMsg(e, 'Erro.') }
}

// config
const novoTerm = ref({ localEstoqueId: null as string | null, nome: 'Caixa' })
async function autorizar() {
  if (tokenLocal.value && !confirm('Este computador já está autorizado. Autorizar de novo (substitui)?')) return
  try {
    const r = (await api.post('/ponto/terminais', { empresaId: auth.empresaId, ...novoTerm.value })).data
    localStorage.setItem('pontoTerminal', r.token); tokenLocal.value = r.token
    notif.ok('Computador autorizado. Abra "Terminal de ponto" para as colaboradoras marcarem.'); carregarConfig()
  } catch (e) { erroMsg(e, 'Erro ao autorizar.') }
}
async function desativar(t: any) {
  if (!confirm(`Desautorizar "${t.nome}"? Ele deixa de registrar ponto.`)) return
  try { await api.delete(`/ponto/terminais/${t.id}`); carregarConfig() } catch (e) { erroMsg(e, 'Erro.') }
}
const pinForm = ref({ usuarioId: null as string | null, pin: '' })
async function salvarPin() {
  try { await api.put('/ponto/pin', { empresaId: auth.empresaId, ...pinForm.value }); notif.ok('PIN salvo.'); pinForm.value = { usuarioId: null, pin: '' }; carregarMes() }
  catch (e) { erroMsg(e, 'Erro ao salvar PIN.') }
}

// impressão do espelho
const esc = (s: any) => String(s ?? '').replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' } as any)[c])
async function imprimirEspelho(c: any) {
  const [a, m] = mes.value.split('-').map(Number)
  let r: any
  try { r = (await api.get('/ponto/espelho', { params: { empresaId: auth.empresaId, usuarioId: c.usuarioId, ano: a, mes: m } })).data } catch (e) { erroMsg(e, 'Erro.'); return }
  let emp: any = {}
  try { emp = (await api.get('/rh-pasta/empresa', { params: { empresaId: auth.empresaId } })).data ?? {} } catch { /* */ }
  const e = r.espelho, ac = r.aceite
  const linhas = e.dias.map((d: any) => `<tr><td>${fmtD(d.data)} ${d.diaSemana}</td><td>${esc(d.escala ?? '—')}</td><td>${esc(d.marcacoes.join('  '))}</td><td style="text-align:right">${hm(d.trabalhado)}</td><td>${esc(d.obs.join(', '))}</td></tr>`).join('')
  const html = `<!DOCTYPE html><html><head><meta charset="utf-8"><title>Espelho de ponto - ${esc(e.nome)}</title>
<style>body{font-family:Arial,sans-serif;font-size:11.5px;margin:28px 40px}table{width:100%;border-collapse:collapse}td,th{border-bottom:1px solid #ccc;padding:3px 4px;text-align:left}
h1{font-size:15px;text-align:center}.ass{display:flex;gap:40px;margin-top:46px}.ass div{flex:1;border-top:1px solid #111;text-align:center;font-size:11px;padding-top:4px}</style></head><body>
<div style="text-align:center"><b>${esc(emp.razaoSocial || 'EcoGranel')}</b>${emp.cnpj ? ` — CNPJ ${esc(emp.cnpj)}` : ''}</div>
<h1>ESPELHO DE PONTO — ${String(e.mes).padStart(2, '0')}/${e.ano}</h1>
<p><b>${esc(e.nome)}</b>${e.cpf ? ` — CPF ${esc(e.cpf)}` : ''}</p>
<table><thead><tr><th>Dia</th><th>Escala</th><th>Marcações</th><th style="text-align:right">Trabalhado</th><th>Obs.</th></tr></thead><tbody>${linhas}</tbody>
<tfoot><tr><th colspan="3">Total (previsto ${hm(e.totalPrevisto)})</th><th style="text-align:right">${hm(e.totalTrabalhado)}</th><th></th></tr></tfoot></table>
<p style="font-size:10.5px">(*) marcação incluída por ajuste com justificativa e aprovação. Marcações registradas em computador autorizado, com PIN pessoal, foto e hora do servidor; registros originais preservados com hash encadeado.</p>
${ac ? `<p style="font-size:11px"><b>Conferência eletrônica:</b> ${ac.concordou ? 'CONCORDOU' : 'CONTESTOU'} em ${ac.em} (IP ${esc(ac.ip)}) — hash ${esc(ac.conteudoHash)}${ac.comentario ? ` — “${esc(ac.comentario)}”` : ''}</p>` : '<p style="font-size:11px">Conferência eletrônica: ainda não realizada.</p>'}
<div class="ass"><div>Empresa</div><div>${esc(e.nome)}</div></div>
<script>window.onload=()=>window.print()<\/script></body></html>`
  const w = window.open('', '_blank')
  if (!w) { notif.erro('Libere pop-ups para imprimir.'); return }
  w.document.write(html); w.document.close()
}

onMounted(() => { carregarMes(); carregarAjustes() })
</script>
