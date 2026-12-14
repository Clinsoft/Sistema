<template>
  <div class="pa-4">
    <div class="d-flex flex-wrap align-center ga-3 mb-4">
      <div>
        <div class="text-h5 font-weight-bold">Faltas e Atestados</div>
        <div class="text-caption text-medium-emphasis">Faltas e faltas médicas lançadas na escala, com os atestados anexados</div>
      </div>
      <v-spacer />
      <v-btn color="primary" variant="flat" prepend-icon="mdi-plus" @click="abrirNovo">Lançar falta / atestado</v-btn>
    </div>

    <div class="d-flex flex-wrap align-center ga-3 mb-4">
      <div class="d-flex align-center ga-1">
        <v-btn icon="mdi-chevron-left" variant="text" @click="mudarMes(-1)" />
        <div class="text-subtitle-1 font-weight-medium text-capitalize" style="min-width:150px;text-align:center">{{ tituloMes }}</div>
        <v-btn icon="mdi-chevron-right" variant="text" @click="mudarMes(1)" />
      </div>
      <v-select v-model="lojaFiltro" :items="[{ id: null, nome: 'Todas as lojas' }, ...auth.lojas]" item-title="nome" item-value="id"
        label="Loja" density="compact" hide-details style="max-width:240px" />
      <v-btn-toggle v-model="tipoFiltro" density="compact" variant="outlined" divided color="primary">
        <v-btn value="">Todos</v-btn><v-btn value="Falta">Faltas</v-btn><v-btn value="Atestado">Atestados</v-btn>
      </v-btn-toggle>
      <v-spacer />
      <v-btn variant="tonal" size="small" prepend-icon="mdi-file-delimited-outline" :disabled="!filtrada.length" @click="exportar">
        Exportar CSV
      </v-btn>
    </div>

    <!-- resumo por colaboradora -->
    <div class="d-flex flex-wrap ga-3 mb-4">
      <v-card v-for="r in resumo" :key="r.usuarioId" variant="outlined" class="pa-3" min-width="200">
        <div class="font-weight-bold">{{ r.nome }}</div>
        <div class="text-caption text-medium-emphasis mb-1">{{ r.lojas }}</div>
        <div class="d-flex ga-2 flex-wrap">
          <v-chip size="small" color="error" variant="tonal">{{ r.faltas }} falta(s)</v-chip>
          <v-chip size="small" color="amber-darken-3" variant="tonal">{{ r.atestados }} atestado(s)</v-chip>
          <v-chip v-if="r.semAnexo" size="small" color="grey" variant="tonal">{{ r.semAnexo }} sem anexo</v-chip>
        </div>
      </v-card>
      <div v-if="!resumo.length && !carregando" class="text-medium-emphasis">Nenhuma falta ou atestado neste mês. 🎉</div>
    </div>

    <v-card variant="outlined">
      <v-data-table :headers="headers" :items="filtrada" :loading="carregando" density="comfortable"
        items-per-page="50" no-data-text="Nada lançado no período">
        <template #item.data="{ item }">{{ fmtData(item.data) }}</template>
        <template #item.tipo="{ item }">
          <v-chip size="small" :color="item.tipo === 'Falta' ? 'error' : 'amber-darken-3'" variant="tonal">
            {{ item.tipo === 'Falta' ? 'Falta' : 'Atestado' }}
          </v-chip>
        </template>
        <template #item.atestadoNome="{ item }">
          <a v-if="item.atestadoNome" href="#" @click.prevent="verAtestado(item)">
            <v-icon size="small">mdi-paperclip</v-icon> {{ item.atestadoNome }}
          </a>
          <span v-else-if="item.tipo === 'Atestado' && item.atestadoPrazo" class="text-warning text-caption">
            aguardando a colaboradora até {{ fmtPrazo(item.atestadoPrazo) }} — depois vira falta
          </span>
          <span v-else-if="item.tipo === 'Atestado'" class="text-error text-caption">falta anexar</span>
          <span v-else class="text-disabled">—</span>
        </template>
        <template #item.acoes="{ item }">
          <v-btn icon="mdi-pencil" size="small" variant="text" @click="abrirEditar(item)" />
        </template>
      </v-data-table>
    </v-card>

    <!-- lançar / editar -->
    <v-dialog v-model="dlg" max-width="520">
      <v-card v-if="form">
        <v-card-title>{{ form.editando ? 'Editar' : 'Lançar' }} falta / atestado</v-card-title>
        <v-card-text>
          <v-select v-model="form.localEstoqueId" :items="auth.lojas" item-title="nome" item-value="id" label="Loja"
            density="compact" :disabled="form.editando" @update:model-value="carregarColaboradores" />
          <v-autocomplete v-model="form.usuarioId" :items="colaboradores" item-title="nome" item-value="id" label="Colaboradora"
            density="compact" :disabled="form.editando" />
          <v-text-field v-model="form.data" type="date" label="Data" density="compact" :disabled="form.editando" />
          <v-btn-toggle v-model="form.tipo" mandatory color="primary" variant="outlined" divided class="mb-4">
            <v-btn value="Falta">Falta</v-btn><v-btn value="Atestado">Atestado (falta médica)</v-btn>
          </v-btn-toggle>
          <v-text-field v-model="form.observacao" label="Observação (motivo, CID, dias de afastamento…)" density="compact" maxlength="120" />
          <template v-if="form.tipo === 'Atestado'">
            <div v-if="form.atestadoNome" class="text-body-2 mb-2"><v-icon size="small" color="success">mdi-paperclip</v-icon> {{ form.atestadoNome }}</div>
            <v-file-input v-model="arquivo" :label="form.atestadoNome ? 'Trocar atestado' : 'Anexar atestado (foto ou PDF)'"
              accept="image/*,.pdf" prepend-icon="mdi-paperclip" density="compact" show-size />
            <div v-if="!form.atestadoNome" class="text-caption text-medium-emphasis mb-2">Sem o arquivo agora? A colaboradora recebe um aviso no sistema para enviar em até 48h; se não enviar, vira falta.</div>
          </template>
          <div v-if="aviso" class="text-caption text-warning">{{ aviso }}</div>
        </v-card-text>
        <v-card-actions>
          <v-btn v-if="form.editando" color="error" variant="text" @click="remover">Excluir lançamento</v-btn>
          <v-spacer />
          <v-btn variant="text" @click="dlg = false">Cancelar</v-btn>
          <v-btn color="primary" variant="flat" :loading="salvando" :disabled="!form.usuarioId || !form.data" @click="salvar">Salvar</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted, watch } from 'vue'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'

interface Ocorrencia { usuarioId: string; nome: string; localEstoqueId: string; loja: string; data: string; tipo: string; observacao?: string | null; atestadoNome?: string | null; atestadoPrazo?: string | null }

const auth = useAuthStore()
const notif = useNotifStore()
const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
const fmtData = (s: string) => s.split('-').reverse().join('/')
const fmtPrazo = (s: string) => new Date(s.endsWith('Z') ? s : s + 'Z').toLocaleString('pt-BR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' })

const mes = ref(new Date(new Date().getFullYear(), new Date().getMonth(), 1))
const tituloMes = computed(() => mes.value.toLocaleDateString('pt-BR', { month: 'long', year: 'numeric' }))
function mudarMes(n: number) { mes.value = new Date(mes.value.getFullYear(), mes.value.getMonth() + n, 1) }
const lojaFiltro = ref<string | null>(null)
const tipoFiltro = ref('')
const lista = ref<Ocorrencia[]>([])
const carregando = ref(false)

const headers = [
  { title: 'Data', key: 'data', width: 110 },
  { title: 'Colaboradora', key: 'nome' },
  { title: 'Loja', key: 'loja' },
  { title: 'Tipo', key: 'tipo', width: 120 },
  { title: 'Observação', key: 'observacao' },
  { title: 'Atestado', key: 'atestadoNome', sortable: false },
  { title: '', key: 'acoes', sortable: false, width: 60 },
]

async function carregar() {
  carregando.value = true
  try {
    const fim = new Date(mes.value.getFullYear(), mes.value.getMonth() + 1, 0)
    const r = await api.get('/escala/ocorrencias', { params: { empresaId: auth.empresaId, inicio: iso(mes.value), fim: iso(fim),
      localEstoqueId: lojaFiltro.value ?? undefined } })
    lista.value = r.data
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao carregar.') }
  finally { carregando.value = false }
}
const filtrada = computed(() => tipoFiltro.value ? lista.value.filter(x => x.tipo === tipoFiltro.value) : lista.value)
const resumo = computed(() => {
  const m = new Map<string, { usuarioId: string; nome: string; lojasSet: Set<string>; faltas: number; atestados: number; semAnexo: number }>()
  for (const o of lista.value) {
    const r = m.get(o.usuarioId) ?? { usuarioId: o.usuarioId, nome: o.nome, lojasSet: new Set<string>(), faltas: 0, atestados: 0, semAnexo: 0 }
    r.lojasSet.add(o.loja)
    if (o.tipo === 'Falta') r.faltas++; else { r.atestados++; if (!o.atestadoNome) r.semAnexo++ }
    m.set(o.usuarioId, r)
  }
  return [...m.values()].map(r => ({ ...r, lojas: [...r.lojasSet].join(', ') }))
    .sort((a, b) => (b.faltas + b.atestados) - (a.faltas + a.atestados))
})

async function verAtestado(o: { usuarioId: string; data: string }) {
  try {
    const r = await api.get('/escala/atestado', { params: { empresaId: auth.empresaId, usuarioId: o.usuarioId, data: o.data }, responseType: 'blob' })
    window.open(URL.createObjectURL(r.data), '_blank')
  } catch { notif.erro('Não foi possível abrir o atestado.') }
}

function exportar() {
  const linhas = [['Data', 'Colaboradora', 'Loja', 'Tipo', 'Observação', 'Atestado anexado']]
  for (const o of filtrada.value) linhas.push([fmtData(o.data), o.nome, o.loja, o.tipo, o.observacao ?? '', o.atestadoNome ? 'Sim' : (o.tipo === 'Atestado' ? 'Não' : '')])
  const csv = '﻿' + linhas.map(l => l.map(c => `"${String(c).replace(/"/g, '""')}"`).join(';')).join('\r\n')
  const a = document.createElement('a')
  a.href = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' }))
  a.download = `faltas-atestados-${iso(mes.value).slice(0, 7)}.csv`
  a.click()
}

// ── lançar / editar ──
const dlg = ref(false)
const salvando = ref(false)
const arquivo = ref<File | File[] | null>(null)
const colaboradores = ref<{ id: string; nome: string }[]>([])
const aviso = ref('')
const form = ref<{ editando: boolean; localEstoqueId: string | null; usuarioId: string | null; data: string; tipo: string; observacao: string; atestadoNome: string | null } | null>(null)

async function carregarColaboradores() {
  colaboradores.value = []
  if (!form.value?.localEstoqueId) return
  const hoje = iso(new Date())
  const r = await api.get('/escala', { params: { empresaId: auth.empresaId, localEstoqueId: form.value.localEstoqueId, inicio: hoje, fim: hoje } })
  colaboradores.value = r.data.colaboradores ?? []
}
function abrirNovo() {
  form.value = { editando: false, localEstoqueId: lojaFiltro.value ?? auth.lojaAtualId ?? auth.lojas[0]?.id ?? null,
    usuarioId: null, data: iso(new Date()), tipo: 'Falta', observacao: '', atestadoNome: null }
  arquivo.value = null; aviso.value = ''
  carregarColaboradores()
  dlg.value = true
}
function abrirEditar(o: Ocorrencia) {
  form.value = { editando: true, localEstoqueId: o.localEstoqueId, usuarioId: o.usuarioId, data: o.data, tipo: o.tipo,
    observacao: o.observacao ?? '', atestadoNome: o.atestadoNome ?? null }
  colaboradores.value = [{ id: o.usuarioId, nome: o.nome }]
  arquivo.value = null; aviso.value = ''
  dlg.value = true
}
watch(() => form.value?.data, async (d) => {
  aviso.value = ''
  const f = form.value
  if (!f || f.editando || !d || !f.usuarioId || !f.localEstoqueId) return
  try {
    const r = await api.get('/escala', { params: { empresaId: auth.empresaId, localEstoqueId: f.localEstoqueId, inicio: d, fim: d } })
    const x = (r.data.dias ?? []).find((z: any) => z.usuarioId === f.usuarioId)
    if (x) aviso.value = `Na escala esse dia está como "${x.tipo === 'Trabalho' ? (x.horario || 'Trabalho') : x.tipo}" — será substituído.`
  } catch { /* ignora */ }
})
watch(() => form.value?.usuarioId, () => { if (form.value) { const d = form.value.data; form.value.data = ''; form.value.data = d } })

async function salvar() {
  const f = form.value
  if (!f?.usuarioId || !f.localEstoqueId) return
  salvando.value = true
  try {
    await api.put('/escala', { empresaId: auth.empresaId, localEstoqueId: f.localEstoqueId,
      dias: [{ usuarioId: f.usuarioId, data: f.data, tipo: f.tipo, horario: null, observacao: f.observacao }] })
    const arq = Array.isArray(arquivo.value) ? arquivo.value[0] : arquivo.value
    if (f.tipo === 'Atestado' && arq) {
      const fd = new FormData()
      fd.append('empresaId', auth.empresaId as string); fd.append('usuarioId', f.usuarioId); fd.append('data', f.data); fd.append('arquivo', arq)
      await api.post('/escala/atestado', fd)
    }
    notif.ok('Lançamento salvo.')
    dlg.value = false
    await carregar()
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao salvar.') }
  finally { salvando.value = false }
}
async function remover() {
  const f = form.value
  if (!f?.usuarioId || !f.localEstoqueId) return
  if (!confirm('Excluir este lançamento? O dia fica vazio na escala (e o atestado anexado é apagado).')) return
  salvando.value = true
  try {
    await api.put('/escala', { empresaId: auth.empresaId, localEstoqueId: f.localEstoqueId,
      dias: [{ usuarioId: f.usuarioId, data: f.data, tipo: '', horario: null, observacao: null }] })
    dlg.value = false
    await carregar()
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao excluir.') }
  finally { salvando.value = false }
}

watch([mes, lojaFiltro], carregar)
onMounted(carregar)
</script>
