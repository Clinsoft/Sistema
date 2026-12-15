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
      <v-btn v-for="s in dados.semChecklist" :key="s.usuarioId" size="small" variant="tonal" class="ml-2" @click="novo(s.usuarioId, s.desativadaEm)">{{ s.nome }}</v-btn>
    </v-alert>

    <v-row>
      <v-col v-for="c in dados?.checklists ?? []" :key="c.id" cols="12" md="6">
        <v-card variant="outlined">
          <v-card-title class="d-flex align-center">
            {{ c.nome }}
            <v-spacer />
            <v-chip size="small" :color="c.concluido ? 'success' : 'orange'" variant="tonal">{{ feitos(c) }}/{{ itens.length }}</v-chip>
          </v-card-title>
          <v-card-subtitle>{{ c.loja }} · saída {{ fmtD(c.dataSaida) }} · {{ motivoTxt(c.motivo) }} · rescisão até <b>{{ fmtD(prazo(c.dataSaida)) }}</b></v-card-subtitle>
          <v-card-text>
            <v-progress-linear :model-value="feitos(c) / itens.length * 100" :color="c.concluido ? 'success' : 'orange'" class="mb-2" />
            <v-btn size="small" variant="tonal" @click="editar(c)">Abrir checklist</v-btn>
            <v-btn size="small" variant="text" color="error" class="ml-2" @click="excluir(c)">Excluir</v-btn>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>
    <div v-if="dados && !dados.checklists.length" class="text-center text-medium-emphasis pa-6">Nenhum desligamento em andamento.</div>

    <v-dialog v-model="dlg" max-width="620" scrollable>
      <v-card v-if="form">
        <v-card-title>Checklist de desligamento</v-card-title>
        <v-card-text>
          <v-select v-model="form.usuarioId" :items="colaboradores" item-title="nome" item-value="id" label="Colaboradora" density="compact" :disabled="!!form.existente" />
          <div class="d-flex ga-2">
            <v-text-field v-model="form.dataSaida" type="date" label="Último dia trabalhado" density="compact" />
            <v-select v-model="form.motivo" :items="motivos" item-title="t" item-value="v" label="Motivo" density="compact" />
          </div>
          <v-alert type="info" variant="tonal" density="compact" class="mb-2 text-body-2">
            Prazo para pagar a rescisão e entregar os documentos: <b>{{ fmtD(prazo(form.dataSaida)) }}</b> (10 dias, art. 477). Atraso = multa de 1 salário.
            A previsão de valores fica em RH → Colaboradores → 🧮.
          </v-alert>
          <v-checkbox v-for="i in itens" :key="i" v-model="form.itens[i]" :label="rotulos[i]" density="compact" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="dlg = false">Fechar</v-btn><v-btn color="primary" variant="flat" :loading="salvando" @click="salvar">Salvar</v-btn></v-card-actions>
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
const dados = ref<any>(null)
const colaboradores = ref<any[]>([])
const itens = ref<string[]>([])
const dlg = ref(false)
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
const prazo = (s: string) => { if (!s) return ''; const d = new Date(s + 'T12:00'); d.setDate(d.getDate() + 10); return d.toISOString().slice(0, 10) }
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
  form.value = { existente: false, usuarioId, dataSaida: data ?? hoje(), motivo: 'PedidoDemissao', itens: Object.fromEntries(itens.value.map(i => [i, false])) }
  dlg.value = true
}
function editar(c: any) { form.value = { existente: true, usuarioId: c.usuarioId, dataSaida: c.dataSaida, motivo: c.motivo, itens: { ...c.itens } }; dlg.value = true }
async function salvar() {
  if (!form.value.usuarioId) { notif.erro('Escolha a colaboradora.'); return }
  salvando.value = true
  try {
    const r = (await api.put('/rh-extra/desligamentos', { empresaId: auth.empresaId, ...form.value })).data
    notif.ok(r.concluido ? 'Checklist concluído ✔' : 'Checklist salvo.'); dlg.value = false; await carregar()
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao salvar.') } finally { salvando.value = false }
}
async function excluir(c: any) {
  if (!confirm(`Excluir o checklist de ${c.nome}?`)) return
  await api.delete(`/rh-extra/desligamentos/${c.id}`); await carregar()
}
onMounted(carregar)
</script>
