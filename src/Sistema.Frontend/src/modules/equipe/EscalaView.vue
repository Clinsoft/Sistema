<template>
  <div class="pa-4">
    <div class="d-flex flex-wrap align-center ga-3 mb-4">
      <div>
        <div class="text-h5 font-weight-bold">Escala de Trabalho</div>
        <div class="text-caption text-medium-emphasis">Horários, folgas e feriados da equipe por semana</div>
      </div>
      <v-spacer />
      <v-btn-toggle v-model="aba" mandatory density="comfortable" color="primary" variant="outlined" divided>
        <v-btn value="loja" prepend-icon="mdi-store-outline">Escala da loja</v-btn>
        <v-btn value="minha" prepend-icon="mdi-account-clock-outline">Minha escala</v-btn>
      </v-btn-toggle>
    </div>

    <!-- ── Escala da loja ── -->
    <template v-if="aba === 'loja'">
      <div class="d-flex flex-wrap align-center ga-3 mb-3">
        <v-select v-model="lojaId" :items="auth.lojas" item-title="nome" item-value="id" label="Loja"
          density="compact" hide-details style="max-width:240px" :disabled="ehAtendente" @update:model-value="carregar" />
        <div class="d-flex align-center ga-1">
          <v-btn icon="mdi-chevron-left" variant="text" @click="mudarSemana(-1)" />
          <div class="text-subtitle-1 font-weight-medium" style="min-width:200px;text-align:center">{{ tituloSemana }}</div>
          <v-btn icon="mdi-chevron-right" variant="text" @click="mudarSemana(1)" />
          <v-btn size="small" variant="tonal" @click="irHoje">Hoje</v-btn>
        </div>
        <v-spacer />
        <v-btn v-if="ehGestor" size="small" color="primary" variant="flat" prepend-icon="mdi-auto-fix" @click="abrirGerar">
          Gerar / refazer escala
        </v-btn>
        <v-btn v-if="ehGestor" size="small" variant="tonal" prepend-icon="mdi-content-copy" @click="copiarAnterior">
          Copiar semana anterior
        </v-btn>
      </div>

      <v-card variant="tonal" color="teal" class="mb-3">
        <v-card-text class="d-flex flex-wrap align-center ga-3 py-2">
          <v-icon icon="mdi-basket-fill" />
          <div>
            <div class="text-caption">Abastecimento e reposição da semana</div>
            <div class="text-subtitle-1 font-weight-bold">
              {{ abastecedora?.nome ?? 'Ninguém definido' }}
              <span v-if="abastecedoraAuto" class="text-caption font-weight-regular">(automático: quem abre a loja)</span>
            </div>
          </div>
          <v-spacer />
          <v-select v-if="ehGestor" :model-value="abastecedora?.id ?? null" :items="colaboradores" item-title="nome" item-value="id"
            label="Trocar responsável" density="compact" hide-details clearable style="max-width:260px"
            @update:model-value="trocarAbastecedora" />
          <v-btn size="small" variant="text" :prepend-icon="verChecklist ? 'mdi-chevron-up' : 'mdi-format-list-checks'"
            @click="verChecklist = !verChecklist">Checklist</v-btn>
        </v-card-text>
        <v-expand-transition>
          <div v-if="verChecklist" class="px-4 pb-3"><ChecklistAbastecimento :loja-id="lojaId" :inicio-semana="diasSemana[0].iso" /></div>
        </v-expand-transition>
      </v-card>

      <v-alert v-for="a in alertas" :key="a" type="warning" variant="tonal" density="compact" class="mb-2">{{ a }}</v-alert>

      <v-card variant="outlined">
        <div style="overflow-x:auto">
          <table class="esc">
            <thead>
              <tr>
                <th class="col-dia">Dia</th>
                <th v-for="c in colaboradores" :key="c.id" class="col-pessoa">
                  <div>{{ primeiroNome(c.nome) }}</div>
                  <v-chip v-if="ehGestor && aceiteDe(c.id)" size="x-small" class="mt-1"
                    :color="corAceite(aceiteDe(c.id)!.situacao)" variant="tonal">{{ textoAceite(aceiteDe(c.id)!) }}</v-chip>
                </th>
              </tr>
            </thead>
            <tbody>
              <tr v-if="!colaboradores.length">
                <td :colspan="1 + colaboradores.length" class="text-center text-medium-emphasis pa-6">
                  {{ carregando ? 'Carregando…' : 'Nenhuma colaboradora vinculada a esta loja (Cadastros → Colaboradores → Unidade).' }}
                </td>
              </tr>
              <tr v-for="d in diasSemana" :key="d.iso" :class="{ hoje: d.iso === hojeIso }">
                <td class="col-dia font-weight-bold">{{ d.semana }} {{ d.rotulo }}</td>
                <td v-for="c in colaboradores" :key="c.id">
                  <div class="cel" :class="[classe(dia(c.id, d.iso)), { edit: ehGestor }]" @click="abrir(c, d)">
                    <template v-if="dia(c.id, d.iso)">
                      <div class="hr">{{ rotulo(dia(c.id, d.iso)!) }}</div>
                      <div class="obs">{{ dia(c.id, d.iso)!.observacao || papel(dia(c.id, d.iso)) }}</div>
                    </template>
                    <span v-else class="text-disabled">—</span>
                  </div>
                </td>
              </tr>
              <tr v-if="colaboradores.length" class="tot">
                <td class="col-dia">Folgas</td>
                <td v-for="c in colaboradores" :key="c.id">{{ diasFolga(c.id) || '—' }}</td>
              </tr>
              <tr v-if="colaboradores.length" class="tot">
                <td class="col-dia">Horas</td>
                <td v-for="c in colaboradores" :key="c.id">{{ horasSemana(c.id) }}</td>
              </tr>
            </tbody>
          </table>
        </div>
      </v-card>

      <div class="d-flex flex-wrap ga-3 mt-3 text-caption">
        <span class="leg abre">Abre (8h)</span><span class="leg meio">Meio (10h)</span>
        <span class="leg fecha">Fecha (21h)</span><span class="leg dom">Domingo / outros</span>
        <span class="leg folga">Folga</span><span class="leg feriado">Feriado</span>
      </div>
    </template>

    <!-- ── Minha escala ── -->
    <template v-else>
      <v-card v-for="t in minhasTarefas" :key="t.inicioSemana" variant="tonal" color="teal" max-width="640" class="mb-3">
        <v-card-text>
          <div class="d-flex align-center ga-2 mb-2">
            <v-icon icon="mdi-basket-fill" />
            <b>Você é a responsável pelo abastecimento na semana de {{ fmt(t.inicioSemana) }} a {{ fmt(somar(t.inicioSemana, 6)) }}</b>
          </div>
          <ChecklistAbastecimento :loja-id="t.localEstoqueId" :inicio-semana="t.inicioSemana" />
        </v-card-text>
      </v-card>
      <v-card variant="outlined" max-width="640">
        <v-list density="comfortable">
          <v-list-item v-if="!minha.length" :title="carregando ? 'Carregando…' : 'Nenhuma escala lançada para você nos próximos 14 dias.'" />
          <v-list-item v-for="m in minha" :key="m.data" :class="{ 'bg-green-lighten-5': m.data === hojeIso }">
            <template #prepend>
              <div class="mr-4 text-center" style="width:54px">
                <div class="text-caption text-uppercase">{{ semanaCurta(m.data) }}</div>
                <div class="text-h6">{{ m.data.slice(8, 10) }}/{{ m.data.slice(5, 7) }}</div>
              </div>
            </template>
            <v-list-item-title>
              <span class="cel d-inline-block px-2" :class="classe(m)">{{ rotulo(m) }}</span>
            </v-list-item-title>
            <v-list-item-subtitle>{{ [m.observacao, m.loja].filter(Boolean).join(' · ') }}</v-list-item-subtitle>
          </v-list-item>
        </v-list>
      </v-card>
    </template>

    <!-- ── Gerar / refazer ── -->
    <v-dialog v-model="dlgGerar" max-width="480">
      <v-card>
        <v-card-title>Gerar / refazer escala</v-card-title>
        <v-card-text>
          <p class="text-body-2 mb-3">
            O sistema monta a escala 5x2 com as atendentes ativas desta loja, continuando o rodízio dos dias anteriores
            (duplas de domingo, folgas, fim de semana livre, abre/meio/fecha). Use também quando alguém entrar ou sair:
            refaz só a partir da data escolhida. A escala gerada automaticamente sai todo dia 10 dos meses ímpares (2 meses à frente).
          </p>
          <div class="d-flex ga-3">
            <v-text-field v-model="gerarIni" type="date" label="A partir de" density="compact" />
            <v-text-field v-model="gerarFim" type="date" label="Até" density="compact" />
          </div>
          <v-alert type="warning" variant="tonal" density="compact">
            Os dias desse período serão substituídos (inclusive ajustes feitos à mão). As colaboradoras vão precisar dar um novo aceite.
          </v-alert>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="dlgGerar = false">Cancelar</v-btn>
          <v-btn color="primary" variant="flat" :loading="gerando" @click="gerar">Gerar</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- ── Editor do dia ── -->
    <v-dialog v-model="dlg" max-width="460">
      <v-card v-if="edit">
        <v-card-title>{{ edit.nome }} · {{ edit.rotuloDia }}</v-card-title>
        <v-card-text>
          <v-btn-toggle v-model="edit.tipo" mandatory color="primary" variant="outlined" divided class="mb-4">
            <v-btn value="Trabalho">Trabalho</v-btn><v-btn value="Folga">Folga</v-btn><v-btn value="Feriado">Feriado</v-btn>
          </v-btn-toggle>
          <template v-if="edit.tipo === 'Trabalho'">
            <div class="text-caption mb-1">Horários prontos</div>
            <div class="d-flex flex-wrap ga-2 mb-3">
              <v-chip v-for="p in presets" :key="p.horario" size="small" :color="p.cor" variant="tonal"
                @click="edit.horario = p.horario; edit.observacao = p.obs ?? edit.observacao">{{ p.nome }}</v-chip>
            </div>
            <v-text-field v-model="edit.horario" label="Horário" placeholder="8h–12h / 14h–18h" density="compact" />
          </template>
          <v-text-field v-model="edit.observacao" label="Observação (pausa, almoço…)" density="compact" />
        </v-card-text>
        <v-card-actions>
          <v-btn color="error" variant="text" @click="salvarDia(true)">Limpar dia</v-btn>
          <v-spacer />
          <v-btn variant="text" @click="dlg = false">Cancelar</v-btn>
          <v-btn color="primary" variant="flat" :loading="salvando" @click="salvarDia(false)">Salvar</v-btn>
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
import ChecklistAbastecimento from './ChecklistAbastecimento.vue'

interface Dia { usuarioId?: string; data: string; tipo: string; horario?: string | null; observacao?: string | null; loja?: string }
const auth = useAuthStore()
const notif = useNotifStore()
const ehGestor = computed(() => ['Administrador', 'Gerente'].includes(auth.usuario?.role ?? ''))
const ehAtendente = computed(() => auth.usuario?.role === 'Atendente')

const aba = ref<'loja' | 'minha'>('loja')
const lojaId = ref<string | null>(auth.lojaAtualId ?? auth.lojas[0]?.id ?? null)
const carregando = ref(false)
const salvando = ref(false)
const colaboradores = ref<{ id: string; nome: string }[]>([])
const dias = ref<Dia[]>([])
const minha = ref<Dia[]>([])
const tarefas = ref<{ inicioSemana: string; usuarioId: string; auto: boolean }[]>([])
const minhasTarefas = ref<{ inicioSemana: string; localEstoqueId: string }[]>([])
const verChecklist = ref(false)

const presets = [
  { nome: 'Abre 8h', horario: '8h–12h / 14h–18h', cor: 'green' },
  { nome: 'Meio 10h', horario: '10h–14h / 16h–20h', cor: 'blue' },
  { nome: 'Fecha 21h', horario: '11h–16h / 18h–21h', cor: 'orange' },
  { nome: 'Domingo 8h–14h', horario: '8h–14h', cor: 'purple' },
  { nome: 'Véspera 8h–18h', horario: '8h–12h / 14h–18h', cor: 'teal' },
]

// ── datas (sem fuso: trabalha com yyyy-mm-dd local) ──
const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
const parse = (s: string) => { const [y, m, d] = s.split('-').map(Number); return new Date(y, m - 1, d) }
const hojeIso = iso(new Date())
const domingoDe = (d: Date) => { const x = new Date(d); x.setDate(x.getDate() - x.getDay()); return x }
const inicioSemana = ref(domingoDe(new Date()))
const SEM = ['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb']
const semanaCurta = (s: string) => SEM[parse(s).getDay()]
const diasSemana = computed(() => Array.from({ length: 7 }, (_, i) => {
  const d = new Date(inicioSemana.value); d.setDate(d.getDate() + i)
  return { iso: iso(d), semana: SEM[i], rotulo: `${String(d.getDate()).padStart(2, '0')}/${String(d.getMonth() + 1).padStart(2, '0')}` }
}))
const tituloSemana = computed(() => `${diasSemana.value[0].rotulo} a ${diasSemana.value[6].rotulo}/${diasSemana.value[6].iso.slice(0, 4)}`)
const fmt = (s: string) => `${s.slice(8, 10)}/${s.slice(5, 7)}`
const somar = (s: string, n: number) => { const d = parse(s); d.setDate(d.getDate() + n); return iso(d) }
const tarefaSemana = computed(() => tarefas.value.find(t => t.inicioSemana === diasSemana.value[0].iso))
const abastecedora = computed(() => colaboradores.value.find(c => c.id === tarefaSemana.value?.usuarioId) ?? null)
const abastecedoraAuto = computed(() => !!tarefaSemana.value?.auto)
type Aceite = { usuarioId: string; situacao: string; aceitoEm: string | null; ip: string | null }
const aceites = ref<Aceite[]>([])
const mesRef = computed(() => parse(diasSemana.value[3].iso))   // quarta define o mês da semana
const aceiteDe = (uid: string) => aceites.value.find(a => a.usuarioId === uid)
const corAceite = (s: string) => s === 'Aceito' ? 'green' : s === 'Alterada' ? 'orange' : 'red'
const textoAceite = (a: Aceite) => {
  const mes = mesRef.value.toLocaleDateString('pt-BR', { month: 'short' }).replace('.', '')
  if (a.situacao === 'Aceito') return `Ciente (${mes}) ${new Date(a.aceitoEm!).toLocaleDateString('pt-BR', { day: '2-digit', month: '2-digit' })}`
  return a.situacao === 'Alterada' ? `Escala alterada — aceite pendente (${mes})` : `Aceite pendente (${mes})`
}
async function carregarAceites() {
  if (!ehGestor.value || !lojaId.value) return
  try {
    aceites.value = (await api.get('/escala/aceite', { params: { empresaId: auth.empresaId, localEstoqueId: lojaId.value,
      ano: mesRef.value.getFullYear(), mes: mesRef.value.getMonth() + 1 } })).data
  } catch { aceites.value = [] }
}
async function trocarAbastecedora(uid: string | null) {
  try {
    await api.put('/escala/tarefa', { empresaId: auth.empresaId, localEstoqueId: lojaId.value,
      inicioSemana: diasSemana.value[0].iso, tarefa: 'Abastecimento', usuarioId: uid })
    notif.ok(uid ? 'Responsável pelo abastecimento definida.' : 'Voltou para o automático (quem abre).')
    await carregar()
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao salvar.') }
}
function mudarSemana(n: number) { const d = new Date(inicioSemana.value); d.setDate(d.getDate() + 7 * n); inicioSemana.value = d }
function irHoje() { inicioSemana.value = domingoDe(new Date()) }

// ── leitura ──
const mapa = computed(() => { const m = new Map<string, Dia>(); for (const d of dias.value) m.set(`${d.usuarioId}|${d.data}`, d); return m })
const dia = (uid: string, data: string) => mapa.value.get(`${uid}|${data}`)
const rotulo = (d: Dia) => d.tipo === 'Folga' ? 'Folga' : d.tipo === 'Feriado' ? 'Feriado' : (d.horario || 'Trabalho')
function faixas(h?: string | null) {
  const r: [number, number][] = []
  const re = /(\d{1,2})(?:[h:](\d{2})?)?\s*[–-]\s*(\d{1,2})(?:[h:](\d{2})?)?/g
  let m: RegExpExecArray | null
  while ((m = re.exec(h ?? ''))) r.push([+m[1] + (+(m[2] ?? 0)) / 60, +m[3] + (+(m[4] ?? 0)) / 60])
  return r
}
function classe(d?: Dia) {
  if (!d) return ''
  if (d.tipo === 'Folga') return 'folga'
  if (d.tipo === 'Feriado') return 'feriado'
  const f = faixas(d.horario); if (!f.length) return 'dom'
  const ini = f[0][0], fim = f[f.length - 1][1]
  if (fim >= 21) return 'fecha'
  if (ini >= 10 && ini < 11) return 'meio'
  if (ini <= 8 && f.length > 1) return 'abre'
  return 'dom'
}
const horas = (d?: Dia) => d?.tipo === 'Trabalho' ? faixas(d.horario).reduce((s, [a, b]) => s + (b - a), 0) : 0
const horasSemana = (uid: string) => {
  const h = diasSemana.value.reduce((s, d) => s + horas(dia(uid, d.iso)), 0)
  return `${Number.isInteger(h) ? h : h.toFixed(1).replace('.', ',')}h`
}
const primeiroNome = (n: string) => n.split(' ')[0]
const papel = (d?: Dia) => ({ abre: 'abre', meio: 'meio', fecha: 'fecha' } as Record<string, string>)[classe(d)] ?? ''
const diasFolga = (uid: string) => diasSemana.value.filter(d => dia(uid, d.iso)?.tipo === 'Folga').map(d => d.semana).join(', ')
const folgasSemana = (uid: string) => diasSemana.value.filter(d => dia(uid, d.iso)?.tipo === 'Folga').length

// alertas: fechou às 21h e abre às 8h no dia seguinte
const alertas = computed(() => {
  const out: string[] = []
  const ds = [...diasSemana.value]
  for (const c of colaboradores.value)
    for (let i = 0; i < ds.length - 1; i++) {
      const a = dia(c.id, ds[i].iso), b = dia(c.id, ds[i + 1].iso)
      const fa = faixas(a?.tipo === 'Trabalho' ? a.horario : ''), fb = faixas(b?.tipo === 'Trabalho' ? b.horario : '')
      if (fa.length && fb.length && fa[fa.length - 1][1] >= 21 && fb[0][0] <= 8)
        out.push(`${c.nome} fecha às 21h em ${ds[i].rotulo} e abre às 8h em ${ds[i + 1].rotulo}.`)
    }
  return out
})

async function carregar() {
  if (!lojaId.value) return
  carregando.value = true
  try {
    const r = await api.get('/escala', { params: {
      empresaId: auth.empresaId, localEstoqueId: lojaId.value,
      inicio: diasSemana.value[0].iso, fim: diasSemana.value[6].iso } })
    colaboradores.value = r.data.colaboradores
    dias.value = r.data.dias
    tarefas.value = r.data.tarefas ?? []
    carregarAceites()
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao carregar a escala.') }
  finally { carregando.value = false }
}
async function carregarMinha() {
  carregando.value = true
  try {
    const ini = new Date(); const fim = new Date(); fim.setDate(fim.getDate() + 13)
    const r = await api.get('/escala/minha', { params: { empresaId: auth.empresaId, inicio: iso(ini), fim: iso(fim) } })
    minha.value = r.data.dias ?? []
    minhasTarefas.value = r.data.tarefas ?? []
  } catch { minha.value = []; minhasTarefas.value = [] }
  finally { carregando.value = false }
}

// ── edição ──
const dlg = ref(false)
const edit = ref<{ usuarioId: string; nome: string; data: string; rotuloDia: string; tipo: string; horario: string; observacao: string } | null>(null)
function abrir(c: { id: string; nome: string }, d: { iso: string; semana: string; rotulo: string }) {
  if (!ehGestor.value) return
  const x = dia(c.id, d.iso)
  edit.value = { usuarioId: c.id, nome: c.nome, data: d.iso, rotuloDia: `${d.semana} ${d.rotulo}`,
    tipo: x?.tipo ?? 'Trabalho', horario: x?.horario ?? '', observacao: x?.observacao ?? '' }
  dlg.value = true
}
async function gravar(lista: Dia[]) {
  await api.put('/escala', { empresaId: auth.empresaId, localEstoqueId: lojaId.value, dias: lista })
}
async function salvarDia(limpar: boolean) {
  if (!edit.value) return
  salvando.value = true
  try {
    const e = edit.value
    await gravar([{ usuarioId: e.usuarioId, data: e.data, tipo: limpar ? '' : e.tipo,
      horario: e.tipo === 'Trabalho' ? e.horario : null, observacao: e.observacao }])
    dlg.value = false
    await carregar()
  } catch (err: any) { notif.erro(err?.response?.data?.mensagem ?? 'Erro ao salvar.') }
  finally { salvando.value = false }
}
const dlgGerar = ref(false)
const gerando = ref(false)
const gerarIni = ref('')
const gerarFim = ref('')
function abrirGerar() {
  const amanha = new Date(); amanha.setDate(amanha.getDate() + 1)
  const fim = new Date(amanha.getFullYear(), amanha.getMonth() + 2, 0)
  gerarIni.value = iso(amanha); gerarFim.value = iso(fim)
  dlgGerar.value = true
}
async function gerar() {
  if (!gerarIni.value || !gerarFim.value) return
  gerando.value = true
  try {
    const r = await api.post('/escala/gerar', { empresaId: auth.empresaId, localEstoqueId: lojaId.value,
      inicio: gerarIni.value, fim: gerarFim.value })
    notif.ok(`Escala gerada: ${r.data.dias} dias.` + (r.data.avisos?.length ? ' Atenção: ' + r.data.avisos.join(' ') : ''))
    dlgGerar.value = false
    await carregar()
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao gerar a escala.') }
  finally { gerando.value = false }
}
async function copiarAnterior() {
  if (!lojaId.value) return
  try {
    const ini = new Date(inicioSemana.value); ini.setDate(ini.getDate() - 7)
    const fim = new Date(ini); fim.setDate(fim.getDate() + 6)
    const r = await api.get('/escala', { params: { empresaId: auth.empresaId, localEstoqueId: lojaId.value, inicio: iso(ini), fim: iso(fim) } })
    const lista: Dia[] = (r.data.dias as Dia[]).map(d => { const x = parse(d.data); x.setDate(x.getDate() + 7); return { ...d, data: iso(x) } })
    if (!lista.length) { notif.erro('A semana anterior está vazia.'); return }
    await gravar(lista)
    notif.ok(`${lista.length} dia(s) copiados.`)
    await carregar()
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao copiar.') }
}

watch(inicioSemana, carregar)
watch(aba, a => { if (a === 'minha') carregarMinha(); else carregar() })
onMounted(() => { if (ehAtendente.value) aba.value = 'minha'; carregar() })
</script>

<style scoped>
.esc { border-collapse: collapse; width: 100%; min-width: 720px; font-size: 13px; }
.esc th, .esc td { border-bottom: 1px solid rgba(128,128,128,.2); padding: 6px; text-align: center; vertical-align: top; }
.esc th { font-weight: 600; font-size: 12px; }
.esc th.hoje, .esc td.hoje { background: rgba(46,125,50,.06); }
.col-dia { text-align: left !important; white-space: nowrap; width: 110px; }
.col-pessoa { min-width: 170px; text-align: left !important; }
.esc td { text-align: left; }
.hr { font-weight: 500; font-size: 14px; }
.tot td { font-size: 13px; color: rgba(var(--v-theme-on-surface), .7); }
.esc tr.hoje td { background: rgba(46,125,50,.06); }
.cel { border-radius: 8px; padding: 6px 10px; min-height: 44px; line-height: 1.35; }
.cel.edit { cursor: pointer; }
.cel.edit:hover { outline: 2px solid rgba(46,125,50,.5); }
.obs { font-size: 11px; opacity: .8; }
.resumo { white-space: nowrap; }
.abre, .leg.abre { background: #e3f1e2; color: #245f2d; }
.meio, .leg.meio { background: #e6eefb; color: #2b4f8a; }
.fecha, .leg.fecha { background: #f6e8dc; color: #8a4b1c; }
.dom, .leg.dom { background: #efe8f7; color: #5b3f86; }
.folga, .leg.folga { background: #eef0ec; color: #6b7569; }
.feriado, .leg.feriado { background: #fbe3e3; color: #a12f2f; }
.leg { border-radius: 4px; padding: 2px 8px; }
</style>
