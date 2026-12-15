<template>
  <div class="pa-4">
    <div class="d-flex flex-wrap align-center ga-3 mb-3">
      <div>
        <div class="text-h5 font-weight-bold">Feriados</div>
        <div class="text-caption text-medium-emphasis">Calendário de feriados por loja e compensação de quem trabalhou: pagar em dobro ou folga compensatória</div>
      </div>
      <v-spacer />
      <v-text-field v-model.number="ano" type="number" label="Ano" density="compact" hide-details style="max-width: 110px" @update:model-value="carregar" />
    </div>

    <v-row>
      <v-col cols="12" md="5">
        <v-card variant="outlined">
          <v-card-title class="d-flex align-center text-subtitle-1">
            Calendário {{ ano }}
            <v-spacer />
            <v-btn size="small" variant="tonal" prepend-icon="mdi-flag" :loading="incluindo" @click="nacionais">Incluir nacionais + SP</v-btn>
          </v-card-title>
          <v-card-text>
            <div class="d-flex flex-wrap ga-2 align-center mb-2">
              <v-text-field v-model="novo.data" type="date" label="Data" density="compact" hide-details style="max-width: 160px" />
              <v-text-field v-model="novo.nome" label="Feriado (ex.: aniversário da cidade)" density="compact" hide-details style="min-width: 180px" />
              <v-select v-model="novo.localEstoqueId" :items="[{ id: null, nome: 'Todas as lojas' }, ...lojas]" item-title="nome" item-value="id"
                label="Vale para" density="compact" hide-details style="max-width: 180px" />
              <v-btn color="primary" icon="mdi-plus" size="small" @click="adicionar" />
            </div>
            <div class="text-caption text-medium-emphasis mb-2">Os municipais variam por cidade — inclua os de cada loja (aniversário da cidade, padroeiro…).</div>
            <v-table density="compact">
              <tbody>
                <tr v-for="f in feriados" :key="f.id">
                  <td style="width: 90px">{{ fmtD(f.data) }} <span class="text-caption text-medium-emphasis">{{ dia(f.data) }}</span></td>
                  <td>{{ f.nome }}</td><td class="text-caption">{{ f.loja }}</td>
                  <td style="width: 40px"><v-btn icon="mdi-delete" size="x-small" variant="text" @click="excluir(f)" /></td>
                </tr>
                <tr v-if="!feriados.length"><td colspan="4" class="text-medium-emphasis text-center">Nenhum feriado cadastrado — clique em "Incluir nacionais + SP".</td></tr>
              </tbody>
            </v-table>
          </v-card-text>
        </v-card>
      </v-col>
      <v-col cols="12" md="7">
        <v-card variant="outlined">
          <v-card-title class="text-subtitle-1">Quem trabalhou no feriado</v-card-title>
          <v-card-text>
            <v-alert type="info" variant="tonal" density="compact" class="mb-3 text-body-2">
              Quem trabalha no feriado tem direito a <b>pagamento em dobro</b> ou a uma <b>folga compensatória</b> (Lei 605/49) — de preferência na mesma semana.
              Escolhendo folga, o dia já é marcado na escala.
            </v-alert>
            <v-table density="compact">
              <thead><tr><th>Data</th><th>Colaboradora</th><th>Compensação</th><th></th></tr></thead>
              <tbody>
                <tr v-for="t in trabalhados" :key="t.usuarioId + t.data">
                  <td>{{ fmtD(t.data) }}<div class="text-caption">{{ t.feriado }}</div></td>
                  <td>{{ t.nome }}<div class="text-caption text-medium-emphasis">{{ t.loja }}</div></td>
                  <td>
                    <v-chip v-if="t.compensacao === 'Dobra'" color="purple" size="small" variant="tonal">Pagar em dobro</v-chip>
                    <v-chip v-else-if="t.compensacao === 'Folga'" color="teal" size="small" variant="tonal">Folga em {{ fmtD(t.folgaEm) }}</v-chip>
                    <v-chip v-else color="orange" size="small" variant="tonal">A definir</v-chip>
                  </td>
                  <td><v-btn size="small" variant="text" @click="abrir(t)">Definir</v-btn></td>
                </tr>
                <tr v-if="!trabalhados.length"><td colspan="4" class="text-medium-emphasis text-center">Ninguém escalado ou com ponto em feriado neste ano.</td></tr>
              </tbody>
            </v-table>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>

    <v-dialog v-model="dlg" max-width="440">
      <v-card v-if="sel">
        <v-card-title>{{ sel.nome }} — {{ fmtD(sel.data) }}</v-card-title>
        <v-card-text>
          <v-radio-group v-model="sel.compensacao" hide-details>
            <v-radio value="Dobra" label="Pagar em dobro (100% sobre o dia)" />
            <v-radio value="Folga" label="Folga compensatória" />
          </v-radio-group>
          <v-text-field v-if="sel.compensacao === 'Folga'" v-model="sel.folgaEm" type="date" label="Dia da folga" density="compact" class="mt-2" />
          <v-text-field v-model="sel.observacao" label="Observação (opcional)" density="compact" />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="dlg = false">Cancelar</v-btn><v-btn color="primary" variant="flat" @click="salvar">Salvar</v-btn></v-card-actions>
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
const ano = ref(new Date().getFullYear())
const feriados = ref<any[]>([])
const trabalhados = ref<any[]>([])
const lojas = ref<any[]>([])
const novo = ref<any>({ data: '', nome: '', localEstoqueId: null })
const incluindo = ref(false)
const dlg = ref(false)
const sel = ref<any>(null)
const fmtD = (s: string) => s ? s.slice(0, 10).split('-').reverse().join('/') : ''
const dia = (s: string) => ['dom', 'seg', 'ter', 'qua', 'qui', 'sex', 'sáb'][new Date(s + 'T12:00').getDay()]
const erro = (e: any, m: string) => notif.erro(e?.response?.data?.mensagem ?? m)

async function carregar() {
  try {
    if (!lojas.value.length) lojas.value = (await api.get('/locais-estoque', { params: { empresaId: auth.empresaId } })).data?.filter?.((l: any) => l.ativo !== false) ?? []
    const p = { empresaId: auth.empresaId, ano: ano.value }
    const [f, t] = await Promise.all([api.get('/rh-extra/feriados', { params: p }), api.get('/rh-extra/feriados/trabalhados', { params: p })])
    feriados.value = f.data; trabalhados.value = t.data
  } catch (e) { erro(e, 'Erro ao carregar.') }
}
async function nacionais() {
  incluindo.value = true
  try { const r = (await api.post('/rh-extra/feriados/nacionais', null, { params: { empresaId: auth.empresaId, ano: ano.value } })).data; notif.ok(`${r.incluidos} feriado(s) incluído(s).`); await carregar() }
  catch (e) { erro(e, 'Erro.') } finally { incluindo.value = false }
}
async function adicionar() {
  if (!novo.value.data || !novo.value.nome) { notif.erro('Informe a data e o nome.'); return }
  try { await api.post('/rh-extra/feriados', { empresaId: auth.empresaId, ...novo.value }); novo.value = { data: '', nome: '', localEstoqueId: null }; await carregar() }
  catch (e) { erro(e, 'Erro ao incluir.') }
}
async function excluir(f: any) {
  if (!confirm(`Excluir o feriado ${f.nome}?`)) return
  try { await api.delete(`/rh-extra/feriados/${f.id}`); await carregar() } catch (e) { erro(e, 'Erro.') }
}
function abrir(t: any) { sel.value = { ...t, compensacao: t.compensacao ?? 'Folga', folgaEm: t.folgaEm ?? '' }; dlg.value = true }
async function salvar() {
  try {
    await api.post('/rh-extra/feriados/compensar', { empresaId: auth.empresaId, usuarioId: sel.value.usuarioId, data: sel.value.data,
      compensacao: sel.value.compensacao, folgaEm: sel.value.compensacao === 'Folga' ? sel.value.folgaEm || null : null, observacao: sel.value.observacao })
    dlg.value = false; notif.ok('Compensação salva.'); await carregar()
  } catch (e) { erro(e, 'Erro ao salvar.') }
}
onMounted(carregar)
</script>
