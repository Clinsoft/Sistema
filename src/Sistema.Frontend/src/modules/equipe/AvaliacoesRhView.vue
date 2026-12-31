<template>
  <div class="pa-4">
    <div class="mb-2">
      <div class="text-h5 font-weight-bold">Avaliações e Pesquisas</div>
      <div class="text-caption text-medium-emphasis">Avaliação do período de experiência, entrevista de desligamento e pesquisa de clima anônima</div>
    </div>
    <v-tabs v-model="aba" color="primary" class="mb-4">
      <v-tab value="Experiencia" prepend-icon="mdi-account-clock-outline">Experiência</v-tab>
      <v-tab value="Saida" prepend-icon="mdi-exit-run">Desligamento</v-tab>
      <v-tab value="clima" prepend-icon="mdi-weather-partly-cloudy">Clima</v-tab>
    </v-tabs>

    <!-- ═══ EXPERIÊNCIA / SAÍDA ═══ -->
    <template v-if="aba !== 'clima'">
      <div class="d-flex mb-3">
        <div class="text-caption text-medium-emphasis">
          <template v-if="aba === 'Experiencia'">Avalie no dia 45 (prorrogar ou encerrar) e no dia 90 (efetivar ou encerrar). O painel de Pendências avisa quando chega a hora.</template>
          <template v-else>Converse com quem está saindo e registre o motivo real — é o que mostra onde a empresa perde gente.</template>
        </div>
        <v-spacer />
        <v-btn color="primary" prepend-icon="mdi-plus" @click="novoForm()">{{ aba === 'Experiencia' ? 'Nova avaliação' : 'Nova entrevista' }}</v-btn>
      </div>

      <v-card v-if="aba === 'Saida' && motivosResumo.length" variant="tonal" class="pa-3 mb-3">
        <div class="text-subtitle-2 mb-1">Motivos de saída</div>
        <span v-for="m in motivosResumo" :key="m.m" class="mr-4 text-body-2">{{ m.m }}: <b>{{ m.n }}</b></span>
      </v-card>

      <v-card variant="outlined">
        <v-table density="comfortable">
          <thead>
            <tr><th>Data</th><th>Colaboradora</th><th v-if="aba === 'Experiencia'">Período</th><th>Média</th>
              <th>{{ aba === 'Experiencia' ? 'Decisão' : 'Motivo' }}</th><th>Comentário</th><th class="text-right">Ações</th></tr>
          </thead>
          <tbody>
            <tr v-for="f in forms" :key="f.id">
              <td>{{ fmtD(f.data) }}</td>
              <td><div class="font-weight-medium">{{ f.nome }}</div><div class="text-caption text-medium-emphasis">{{ f.loja }}</div></td>
              <td v-if="aba === 'Experiencia'">{{ f.referencia }} dias</td>
              <td><v-chip size="small" :color="corMedia(f.media)" variant="tonal">{{ f.media ?? '—' }}</v-chip></td>
              <td><v-chip size="small" :color="corDecisao(f.decisao)" variant="tonal">{{ f.decisao }}</v-chip></td>
              <td class="text-caption" style="max-width: 360px">{{ f.comentario }}</td>
              <td class="text-right text-no-wrap">
                <v-btn icon="mdi-pencil" size="small" variant="text" @click="editarForm(f)" />
                <v-btn icon="mdi-delete" size="small" variant="text" color="error" @click="excluirForm(f)" />
              </td>
            </tr>
            <tr v-if="!forms.length"><td colspan="7" class="text-center text-medium-emphasis pa-4">Nada registrado ainda.</td></tr>
          </tbody>
        </v-table>
      </v-card>
    </template>

    <!-- ═══ CLIMA ═══ -->
    <template v-else>
      <div class="d-flex mb-3">
        <div class="text-caption text-medium-emphasis">
          Abra uma pesquisa por um período: cada colaboradora recebe um aviso no sistema para responder. As respostas são <b>anônimas</b>
          (o sistema só guarda quem já respondeu, separado da resposta). Recorte por loja e comentários só aparecem com 3+ respostas.
        </div>
        <v-spacer />
        <v-btn color="primary" prepend-icon="mdi-plus" class="ml-3" @click="dlgClima = true">Abrir pesquisa</v-btn>
      </div>
      <v-card v-for="p in pesquisasTela" :key="p.id" variant="outlined" class="mb-3 pa-3">
        <div class="d-flex flex-wrap align-center ga-2">
          <div class="font-weight-bold">{{ p.titulo }}<template v-if="auth.lojaAtual"> · {{ auth.lojaAtual.nome }}</template></div>
          <span class="text-caption text-medium-emphasis">{{ fmtD(p.inicio) }} a {{ fmtD(p.fim) }}</span>
          <v-chip size="small" :color="p.aberta ? 'success' : 'grey'" variant="tonal">{{ p.aberta ? 'Aberta' : 'Encerrada' }}</v-chip>
          <v-chip size="small" variant="tonal">{{ p.respostas }} de {{ p.convidadas }} responderam</v-chip>
          <v-chip v-if="p.media != null" size="small" :color="corMedia(p.media)" variant="flat">Média {{ nota(p.media) }}</v-chip>
          <v-spacer />
          <v-btn v-if="p.aberta" size="small" variant="text" @click="encerrar(p)">Encerrar</v-btn>
        </div>
        <v-alert v-if="p.filtrada && !p.colunas.length" type="info" variant="tonal" density="compact" class="mt-3">
          <template v-if="p.media == null">Esta loja tem {{ p.respostas }} resposta(s). A média aparece a partir de 3, para manter o anonimato.</template>
          <template v-else>A nota de cada pergunta por loja aparece quando todas as lojas tiverem pelo menos 3 respostas, para manter o anonimato.</template>
          Para ver a nota geral das perguntas, escolha "Todas as lojas" no topo da tela.
        </v-alert>
        <div v-else-if="p.respostas" class="mt-3">
          <v-table density="compact">
            <thead><tr>
              <th>Pergunta (nota de 1 a 5)</th><th v-for="c in p.colunas" :key="c.t" class="text-center">{{ c.t }}</th>
            </tr></thead>
            <tbody>
              <tr v-for="q in PERGUNTAS_CLIMA" :key="q.k">
                <td>{{ q.t }}</td>
                <td v-for="c in p.colunas" :key="c.t" class="text-center"><v-chip size="small" variant="tonal" :color="corMedia(c.n?.[q.k])">{{ nota(c.n?.[q.k]) }}</v-chip></td>
              </tr>
            </tbody>
          </v-table>
          <div v-if="!p.perguntaPorLoja" class="text-caption text-medium-emphasis mt-1">
            A nota de cada pergunta por loja aparece quando todas as lojas tiverem pelo menos 3 respostas, para manter o anonimato.
          </div>
          <div v-if="!p.filtrada && p.porLoja.length" class="mt-2 text-body-2">
            Por loja: <span v-for="l in p.porLoja" :key="l.loja" class="mr-3">{{ l.loja }} <b>{{ nota(l.media) }}</b> ({{ l.respostas }} respostas)</span>
          </div>
          <div v-if="p.filtrada" class="mt-2 text-caption text-medium-emphasis">Os comentários não são separados por loja. Para ler, escolha "Todas as lojas".</div>
          <div v-else-if="p.comentarios.length" class="mt-2">
            <div class="text-subtitle-2">Comentários</div>
            <div v-for="(c, i) in p.comentarios" :key="i" class="text-body-2 text-medium-emphasis">“{{ c }}”</div>
          </div>
        </div>
        <!-- Leitura automática das notas -->
        <v-sheet v-if="p.media != null" rounded="lg" border class="mt-3 pa-3">
          <div class="text-subtitle-2 mb-1">Como ler este resultado</div>
          <div class="text-body-2">Média <b>{{ nota(p.media) }}</b> de 5: <b>{{ leitura(p.media).t }}</b>. {{ leitura(p.media).d }}</div>
          <div class="d-flex flex-wrap ga-2 my-2">
            <v-chip size="small" variant="tonal" color="success">4,5 a 5: muito boa</v-chip>
            <v-chip size="small" variant="tonal" color="success">4 a 4,4: boa</v-chip>
            <v-chip size="small" variant="tonal" color="orange-darken-2">3 a 3,9: atenção</v-chip>
            <v-chip size="small" variant="tonal" color="error">Abaixo de 3: ruim</v-chip>
          </div>
          <template v-if="p.colunas.length">
            <div v-if="destaques(p).fortes.length" class="text-body-2 mt-2"><b>Pontos fortes:</b>
              <span v-for="(x, i) in destaques(p).fortes" :key="x.k">{{ i ? '; ' : ' ' }}{{ x.t }} ({{ nota(x.n) }})</span>
            </div>
            <template v-if="destaques(p).atencao.length">
              <div class="text-body-2 font-weight-bold mt-2">Pedem atenção:</div>
              <ul class="text-body-2 pl-5">
                <li v-for="x in destaques(p).atencao" :key="x.k">{{ x.t }} ({{ nota(x.n) }}): {{ DICAS_CLIMA[x.k] }}</li>
              </ul>
            </template>
            <div v-else class="text-body-2 mt-2">Nenhuma pergunta ficou abaixo de 4.</div>
          </template>
          <div class="text-caption text-medium-emphasis mt-2">
            <template v-if="p.respostas < 10">São só {{ p.respostas }} respostas, então uma pessoa sozinha muda bastante a nota. </template>Use como um sinal e compare com a próxima pesquisa. Faixas de referência prática, não é norma oficial.
          </div>
        </v-sheet>
      </v-card>
      <v-alert v-if="!pesquisas.length" type="info" variant="tonal">Nenhuma pesquisa ainda. Sugestão: uma a cada 6 meses.</v-alert>
    </template>

    <!-- dialog experiência/saída -->
    <v-dialog v-model="dlg" max-width="640">
      <v-card v-if="form">
        <v-card-title>{{ form.tipo === 'Experiencia' ? 'Avaliação de experiência' : 'Entrevista de desligamento' }}</v-card-title>
        <v-card-text>
          <v-row dense>
            <v-col cols="12" :sm="form.tipo === 'Experiencia' ? 6 : 8">
              <v-autocomplete v-model="form.usuarioId" :items="pessoas" item-title="nome" item-value="id" label="Colaboradora" density="compact"
                :disabled="form.editando" />
            </v-col>
            <v-col v-if="form.tipo === 'Experiencia'" cols="6" sm="3">
              <v-select v-model="form.referencia" :items="[{ title: '45 dias', value: '45' }, { title: '90 dias', value: '90' }]" label="Período"
                density="compact" :disabled="form.editando" />
            </v-col>
            <v-col cols="6" sm="3"><v-text-field v-model="form.data" type="date" label="Data" density="compact" /></v-col>
          </v-row>
          <div class="text-caption text-medium-emphasis mb-1">Notas de 1 (ruim) a 5 (ótimo)</div>
          <div v-for="q in perguntas" :key="q.k" class="d-flex align-center">
            <div class="text-body-2 flex-grow-1">{{ q.t }}</div>
            <v-rating v-model="form.respostas[q.k]" length="5" density="compact" color="amber-darken-2" hover />
          </div>
          <v-select v-if="form.tipo === 'Experiencia'" v-model="form.decisao" class="mt-2" density="compact" label="Decisão"
            :items="form.referencia === '45' ? ['Prorrogar', 'Encerrar'] : ['Efetivar', 'Encerrar']" />
          <v-combobox v-else v-model="form.decisao" class="mt-2" density="compact" label="Motivo principal da saída" :items="MOTIVOS_SAIDA" />
          <v-textarea v-model="form.comentario" density="compact" rows="3" auto-grow
            :label="form.tipo === 'Experiencia' ? 'Pontos fortes, o que precisa melhorar, combinados' : 'O que ela disse (o que faria ficar, o que mudaria)'" />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="dlg = false">Cancelar</v-btn>
          <v-btn color="primary" variant="flat" :loading="salvando" :disabled="!form.usuarioId" @click="salvarForm">Salvar</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="dlgClima" max-width="460">
      <v-card>
        <v-card-title>Abrir pesquisa de clima</v-card-title>
        <v-card-text>
          <v-text-field v-model="novaP.titulo" label="Título" density="compact" />
          <v-row dense>
            <v-col cols="6"><v-text-field v-model="novaP.inicio" type="date" label="De" density="compact" /></v-col>
            <v-col cols="6"><v-text-field v-model="novaP.fim" type="date" label="Até" density="compact" /></v-col>
          </v-row>
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="dlgClima = false">Cancelar</v-btn>
          <v-btn color="primary" variant="flat" @click="criarPesquisa">Abrir</v-btn></v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, watch, onMounted } from 'vue'
import { useRoute } from 'vue-router'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'
import { PERGUNTAS_EXPERIENCIA, PERGUNTAS_SAIDA, MOTIVOS_SAIDA, PERGUNTAS_CLIMA, DICAS_CLIMA } from './rhPerguntas'

const auth = useAuthStore()
const notif = useNotifStore()
const route = useRoute()
const aba = ref<string>(['Saida', 'clima'].includes(route.query.aba as string) ? route.query.aba as string : 'Experiencia')
const forms = ref<any[]>([])
const pessoas = ref<any[]>([])
const pesquisas = ref<any[]>([])
const hojeIso = new Date(Date.now() - new Date().getTimezoneOffset() * 60000).toISOString().slice(0, 10)
const fmtD = (s: string) => s ? s.slice(0, 10).split('-').reverse().join('/') : ''
const corMedia = (m: number | null) => m == null ? 'grey' : m >= 4 ? 'success' : m >= 3 ? 'orange-darken-2' : 'error'
const corDecisao = (d: string) => d === 'Encerrar' || d?.startsWith('Dispensa') ? 'error' : d === 'Efetivar' ? 'success' : d === 'Prorrogar' ? 'primary' : 'blue-grey'
const perguntas = computed(() => form.value?.tipo === 'Saida' ? PERGUNTAS_SAIDA : PERGUNTAS_EXPERIENCIA)
const motivosResumo = computed(() => {
  const m = new Map<string, number>()
  forms.value.forEach(f => f.decisao && m.set(f.decisao, (m.get(f.decisao) ?? 0) + 1))
  return [...m.entries()].map(([k, n]) => ({ m: k, n })).sort((a, b) => b.n - a.n)
})

async function carregar() {
  try {
    if (aba.value === 'clima') {
      pesquisas.value = (await api.get('/rh-form/clima', { params: { empresaId: auth.empresaId } })).data
    } else {
      const [f, p] = await Promise.all([
        api.get('/rh-form/formularios', { params: { empresaId: auth.empresaId, tipo: aba.value } }),
        api.get('/rh-form/pessoas', { params: { empresaId: auth.empresaId, desligadas: aba.value === 'Saida' } }),
      ])
      forms.value = f.data; pessoas.value = p.data
    }
  } catch { notif.erro('Erro ao carregar.') }
}
watch(aba, carregar)

const dlg = ref(false)
const salvando = ref(false)
const form = ref<any>(null)
function novoForm(usuarioId?: string, referencia?: string) {
  form.value = { tipo: aba.value, usuarioId: usuarioId ?? null, referencia: referencia ?? (aba.value === 'Experiencia' ? '45' : null),
    data: hojeIso, respostas: {}, decisao: null, comentario: '', editando: false }
  dlg.value = true
}
function editarForm(f: any) {
  form.value = { tipo: aba.value, usuarioId: f.usuarioId, referencia: f.referencia, data: f.data, respostas: { ...f.respostas },
    decisao: f.decisao, comentario: f.comentario ?? '', editando: true }
  if (!pessoas.value.some(p => p.id === f.usuarioId)) pessoas.value = [...pessoas.value, { id: f.usuarioId, nome: f.nome }]
  dlg.value = true
}
async function salvarForm() {
  salvando.value = true
  try {
    const f = form.value
    await api.post('/rh-form/formularios', { empresaId: auth.empresaId, tipo: f.tipo, usuarioId: f.usuarioId, referencia: f.referencia,
      respostas: f.respostas, decisao: f.decisao, comentario: f.comentario, data: f.data })
    dlg.value = false
    if (f.tipo === 'Experiencia' && f.decisao === 'Encerrar')
      notif.ok('Salvo. Para encerrar, faça a previsão da rescisão em RH → Colaboradores (🧮) e desative o cadastro.')
    else notif.ok('Salvo.')
    await carregar()
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao salvar.') }
  finally { salvando.value = false }
}
async function excluirForm(f: any) {
  if (!confirm(`Excluir o registro de ${f.nome}?`)) return
  try { await api.delete(`/rh-form/formularios/${f.id}`); await carregar() } catch { notif.erro('Erro ao excluir.') }
}

// clima: segue a loja escolhida no topo (sem loja = as duas juntas)
const pesquisasTela = computed(() => pesquisas.value.map((p: any) => {
  const id = auth.lojaAtualId
  if (!id) return { ...p, filtrada: false, colunas: [{ t: 'Geral', n: p.porPergunta },
    ...(p.perguntaPorLoja ? p.porLoja.map((l: any) => ({ t: l.loja, n: l.porPergunta })) : [])] }
  const l = p.porLoja.find((x: any) => x.lojaId === id)
  const part = p.participacao?.find((x: any) => x.lojaId === id)
  return { ...p, filtrada: true, respostas: part?.respostas ?? 0, convidadas: part?.convidadas ?? 0, media: l?.media ?? null,
    colunas: p.perguntaPorLoja && l ? [{ t: l.loja, n: l.porPergunta }] : [] }
}))
const nota = (v?: number | null) => v == null ? '—' : v.toLocaleString('pt-BR', { minimumFractionDigits: 1, maximumFractionDigits: 2 })
const dlgClima = ref(false)
const fim15 = (() => { const d = new Date(hojeIso + 'T12:00'); d.setDate(d.getDate() + 14); return d.toISOString().slice(0, 10) })()
const novaP = ref({ titulo: `Pesquisa de clima ${hojeIso.slice(0, 4)}`, inicio: hojeIso, fim: fim15 })
// arredonda em 1 casa para a leitura bater com as faixas mostradas (ex.: 3,96 = 4,0 = boa)
const leitura = (m: number) => {
  const v = Math.round(m * 10) / 10
  return v >= 4.5 ? { t: 'muito boa', d: 'Mantenha o que está funcionando.' }
    : v >= 4 ? { t: 'boa', d: 'A equipe está satisfeita, com alguns pontos a melhorar.' }
    : v >= 3 ? { t: 'pede atenção', d: 'Converse com a equipe sobre os pontos mais baixos.' }
    : { t: 'ruim', d: 'Precisa agir logo, começando pelas notas mais baixas.' }
}
// da coluna que está na tela: Geral, ou a loja escolhida
function destaques(p: any) {
  const n = p.colunas[0]?.n ?? {}
  const l = PERGUNTAS_CLIMA.filter(q => n[q.k] != null).map(q => ({ ...q, n: Number(n[q.k]) }))
  return {
    fortes: l.filter(x => x.n >= 4).sort((a, b) => b.n - a.n).slice(0, 3),
    atencao: l.filter(x => x.n < 4).sort((a, b) => a.n - b.n),
  }
}
async function criarPesquisa() {
  try { await api.post('/rh-form/clima', { empresaId: auth.empresaId, ...novaP.value }); dlgClima.value = false; await carregar() }
  catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao abrir.') }
}
async function encerrar(p: any) {
  if (!confirm('Encerrar a pesquisa agora?')) return
  try { await api.post(`/rh-form/clima/${p.id}/encerrar`); await carregar() } catch { notif.erro('Erro ao encerrar.') }
}

onMounted(async () => {
  await carregar()
  if (route.query.u && aba.value === 'Experiencia') novoForm(route.query.u as string, (route.query.ref as string) || '45')
})
</script>
