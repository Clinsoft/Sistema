<template>
  <div class="pa-4">
    <div class="d-flex flex-wrap align-center ga-3 mb-3">
      <div>
        <div class="text-h5 font-weight-bold">Acidentes de trabalho (CAT)</div>
        <div class="text-caption text-medium-emphasis">Registro do acidente e controle da CAT — prazo: 1º dia útil seguinte (óbito: imediato)</div>
      </div>
      <v-spacer />
      <v-btn color="primary" variant="flat" prepend-icon="mdi-plus" @click="novo">Registrar acidente</v-btn>
    </div>
    <v-alert type="info" variant="tonal" density="compact" class="mb-3 text-body-2">
      Vale também o <b>acidente de trajeto</b> (casa ↔ trabalho). Com ou sem afastamento, a CAT é obrigatória e é enviada pelo eSocial (evento S-2210) —
      passe os dados ao contador e registre aqui o número. Afastamento de mais de 15 dias vai para o INSS e dá 12 meses de estabilidade depois da volta.
    </v-alert>
    <v-table density="compact">
      <thead><tr><th>Data</th><th>Colaboradora</th><th>Tipo</th><th>O que aconteceu</th><th>Afastamento</th><th>CAT</th><th></th></tr></thead>
      <tbody>
        <tr v-for="a in lista" :key="a.id">
          <td>{{ fmtDH(a.dataHora) }}</td><td>{{ a.nome }}</td><td>{{ tipos.find(t => t.v === a.tipo)?.t }}</td>
          <td class="text-caption" style="max-width: 320px">{{ a.descricao }}</td>
          <td>{{ a.afastamento ? `${a.diasAfastamento ?? '?'} dia(s)` : 'Não' }}</td>
          <td>
            <v-chip v-if="a.catNumero" color="success" size="small" variant="tonal">Nº {{ a.catNumero }}</v-chip>
            <v-chip v-else :color="a.prazoCat < hoje() ? 'error' : 'orange'" size="small" variant="tonal">Emitir até {{ fmtD(a.prazoCat) }}</v-chip>
            <a v-if="a.temArquivo" href="#" class="ml-1 text-caption" @click.prevent="abrirArq(a)">arquivo</a>
          </td>
          <td><v-btn size="small" variant="text" @click="editar(a)">Editar</v-btn></td>
        </tr>
        <tr v-if="!lista.length"><td colspan="7" class="text-center text-medium-emphasis">Nenhum acidente registrado. 🙏</td></tr>
      </tbody>
    </v-table>

    <v-dialog v-model="dlg" max-width="640" scrollable>
      <v-card v-if="form">
        <v-card-title>{{ form.id ? 'Editar acidente' : 'Registrar acidente' }}</v-card-title>
        <v-card-text>
          <v-select v-model="form.usuarioId" :items="colaboradores" item-title="nome" item-value="id" label="Colaboradora" density="compact" />
          <div class="d-flex ga-2">
            <v-text-field v-model="form.dataHora" type="datetime-local" label="Data e hora" density="compact" />
            <v-select v-model="form.tipo" :items="tipos" item-title="t" item-value="v" label="Tipo" density="compact" />
          </div>
          <v-text-field v-model="form.local" label="Local (ex.: estoque da loja, escada, trajeto de ônibus)" density="compact" />
          <v-textarea v-model="form.descricao" label="O que aconteceu (como, o que estava fazendo)" rows="3" auto-grow density="compact" />
          <v-text-field v-model="form.parteCorpo" label="Parte do corpo atingida / lesão" density="compact" />
          <v-text-field v-model="form.testemunhas" label="Testemunhas (nomes)" density="compact" />
          <div class="d-flex ga-3 align-center">
            <v-checkbox v-model="form.afastamento" label="Houve afastamento" density="compact" hide-details />
            <v-text-field v-if="form.afastamento" v-model.number="form.diasAfastamento" type="number" label="Dias" density="compact" hide-details style="max-width: 100px" />
            <v-checkbox v-model="form.obito" label="Óbito" density="compact" hide-details color="error" />
          </div>
          <v-divider class="my-3" />
          <div class="d-flex ga-2">
            <v-text-field v-model="form.catNumero" label="Nº do recibo da CAT (eSocial)" density="compact" />
            <v-text-field v-model="form.catEmitidaEm" type="date" label="Emitida em" density="compact" />
          </div>
          <v-file-input v-if="form.id" v-model="form.arquivo" accept=".pdf,image/*" label="Anexar CAT / atestado (PDF ou foto)" density="compact" prepend-icon="mdi-paperclip" />
        </v-card-text>
        <v-card-actions>
          <v-btn v-if="form.id && !form.catNumero" variant="text" color="error" @click="excluir">Excluir</v-btn>
          <v-spacer /><v-btn variant="text" @click="dlg = false">Cancelar</v-btn>
          <v-btn color="primary" variant="flat" :loading="salvando" @click="salvar">Salvar</v-btn>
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

const auth = useAuthStore()
const notif = useNotifStore()
const lista = ref<any[]>([])
const colaboradores = ref<any[]>([])
const dlg = ref(false)
const form = ref<any>(null)
const salvando = ref(false)
const tipos = [{ v: 'Tipico', t: 'No trabalho' }, { v: 'Trajeto', t: 'De trajeto' }, { v: 'Doenca', t: 'Doença ocupacional' }]
const fmtD = (s: string) => s ? s.slice(0, 10).split('-').reverse().join('/') : ''
const fmtDH = (s: string) => s ? `${fmtD(s)} ${s.slice(11, 16)}` : ''
const hoje = () => new Date(Date.now() - new Date().getTimezoneOffset() * 60000).toISOString().slice(0, 10)

async function carregar() {
  try {
    const [l, c] = await Promise.all([
      api.get('/rh-extra/acidentes', { params: { empresaId: auth.empresaId } }),
      api.get('/rh-extra/colaboradores', { params: { empresaId: auth.empresaId } }),
    ])
    lista.value = l.data; colaboradores.value = c.data
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao carregar.') }
}
function novo() {
  form.value = { id: null, usuarioId: null, dataHora: new Date(Date.now() - new Date().getTimezoneOffset() * 60000).toISOString().slice(0, 16), tipo: 'Tipico',
    local: '', descricao: '', parteCorpo: '', testemunhas: '', afastamento: false, diasAfastamento: null, obito: false, catNumero: '', catEmitidaEm: null, arquivo: null }
  dlg.value = true
}
function editar(a: any) { form.value = { ...a, catEmitidaEm: a.catEmitidaEm, arquivo: null }; dlg.value = true }
async function salvar() {
  if (!form.value.usuarioId) { notif.erro('Escolha a colaboradora.'); return }
  salvando.value = true
  try {
    const { arquivo, id, ...body } = form.value
    const r = (await api.post('/rh-extra/acidentes', { empresaId: auth.empresaId, ...body, catEmitidaEm: body.catEmitidaEm || null },
      { params: id ? { id } : {} })).data
    const arq = Array.isArray(arquivo) ? arquivo[0] : arquivo
    if (arq) { const fd = new FormData(); fd.append('arquivo', arq); await api.post(`/rh-extra/acidentes/${r.id}/arquivo`, fd) }
    notif.ok('Acidente salvo.'); dlg.value = false; await carregar()
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao salvar.') } finally { salvando.value = false }
}
async function excluir() {
  if (!confirm('Excluir este registro?')) return
  try { await api.delete(`/rh-extra/acidentes/${form.value.id}`); dlg.value = false; await carregar() }
  catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro.') }
}
async function abrirArq(a: any) {
  const r = await api.get(`/rh-extra/acidentes/${a.id}/arquivo`, { responseType: 'blob' })
  window.open(URL.createObjectURL(r.data), '_blank')
}
onMounted(carregar)
</script>
