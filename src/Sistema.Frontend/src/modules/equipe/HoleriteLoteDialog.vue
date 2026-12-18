<template>
  <v-dialog v-model="aberto" max-width="1100" scrollable :persistent="lendo || salvando">
    <v-card>
      <v-card-title class="d-flex align-center">
        Holerites de todas em um PDF só
        <v-spacer /><v-btn icon="mdi-close" variant="text" :disabled="lendo || salvando" @click="aberto = false" />
      </v-card-title>
      <v-divider />
      <v-card-text>
        <div class="d-flex flex-wrap ga-2 align-center mb-2">
          <v-file-input v-model="arquivo" accept=".pdf" label="PDF que o contador mandou" density="compact" hide-details prepend-icon="mdi-paperclip"
            style="min-width: 260px" :disabled="lendo || salvando" @update:model-value="linhas = []; lido = false" />
          <v-btn color="primary" variant="flat" prepend-icon="mdi-text-recognition" :loading="lendo" :disabled="!pdf || salvando" @click="ler">Ler o PDF</v-btn>
        </div>
        <div v-if="lendo" class="text-caption">Lendo as páginas… pode levar até um minuto quando o PDF é imagem.</div>

        <template v-if="lido">
          <div class="d-flex flex-wrap ga-2 align-center my-3">
            <v-select v-model="tipo" :items="tipos" label="Tipo" density="compact" hide-details style="max-width: 190px" @update:model-value="carregarContas" />
            <v-text-field v-model="comp" type="month" label="Competência" density="compact" hide-details style="max-width: 180px" @update:model-value="carregarContas" />
            <v-text-field v-model="vencimento" type="date" label="Vencimento das contas novas" density="compact" hide-details style="max-width: 210px" />
          </div>
          <v-alert v-if="ocr" type="info" variant="tonal" density="compact" class="mb-2 text-body-2">
            Este PDF é uma imagem: os valores foram lidos automaticamente. <b>Confira cada líquido com o holerite</b> antes de publicar.
          </v-alert>
          <v-alert v-if="semPessoa.length" type="warning" variant="tonal" density="compact" class="mb-2 text-body-2">
            Não reconheci a funcionária da(s) página(s) {{ semPessoa.flatMap(l => l.paginas).join(', ') }}. Escolha o nome; sem nome, a página não é publicada.
          </v-alert>
          <v-table density="compact">
            <thead><tr><th>Pág.</th><th>Funcionária</th><th>Líquido (R$)</th><th>Meu RH</th><th>Conta a pagar</th></tr></thead>
            <tbody>
              <tr v-for="l in linhas" :key="l.paginas[0]">
                <td><a href="#" @click.prevent="verPagina(l.paginas[0])">{{ l.paginas.join(', ') }}</a></td>
                <td style="min-width: 220px">
                  <v-autocomplete v-model="l.usuarioId" :items="pessoas" item-title="rotulo" item-value="id" density="compact" hide-details variant="plain" placeholder="Escolha" @update:model-value="sugerir(l)" />
                  <div v-if="l.divergente" class="text-caption text-orange">Tipo ou mês diferente das outras páginas — confira.</div>
                </td>
                <td style="min-width: 130px">
                  <v-text-field v-model="l.valor" density="compact" hide-details variant="plain" inputmode="decimal" placeholder="0,00" />
                  <div v-if="l.vencimentos != null" class="text-caption text-medium-emphasis">{{ brl(l.vencimentos) }} − {{ brl(l.descontos) }}</div>
                  <div v-if="!l.confiavel" class="text-caption text-orange">Confira este valor</div>
                </td>
                <td>
                  <v-checkbox v-model="l.publicar" density="compact" hide-details :disabled="!l.usuarioId" />
                  <div v-if="publicado(l)" class="text-caption text-orange">{{ publicado(l).ciente ? 'Já confirmado por ela' : 'Já enviado (substitui)' }}</div>
                </td>
                <td style="min-width: 280px">
                  <v-select v-model="l.conta" :items="opcoes(l)" density="compact" hide-details variant="plain" :disabled="!l.usuarioId" />
                  <div v-if="contaAtual(l)" class="text-caption" :class="contaAtual(l).valor === num(l.valor) ? 'text-medium-emphasis' : 'text-orange font-weight-bold'">
                    {{ contaAtual(l).valor === num(l.valor) ? `R$ ${brl(contaAtual(l).valor)} — valor já está certo` : `R$ ${brl(contaAtual(l).valor)} → R$ ${brl(num(l.valor))}` }}
                  </div>
                  <div v-for="c in contasDe(l).filter(c => !c.aberta)" :key="c.id" class="text-caption text-medium-emphasis">Já baixada: {{ c.descricao }} · R$ {{ brl(c.valor) }}</div>
                </td>
              </tr>
            </tbody>
          </v-table>
          <div class="text-body-2 mt-3">Total das contas a pagar: <b>R$ {{ brl(total) }}</b></div>
          <div class="text-caption text-medium-emphasis">
            Contas já pagas não são alteradas. INSS e FGTS não são criados aqui (vêm nas guias).
            <span v-if="tipo === '13º 2ª parcela'">As provisões de 13º do ano ainda em aberto serão canceladas, para não contar em dobro.</span>
          </div>
        </template>
      </v-card-text>
      <v-divider />
      <v-card-actions v-if="lido">
        <v-spacer />
        <v-btn variant="text" :disabled="salvando" @click="aberto = false">Cancelar</v-btn>
        <v-btn color="green" variant="flat" prepend-icon="mdi-check" :loading="salvando" :disabled="!itens.length" @click="confirmar">
          Publicar {{ itens.filter(i => i.publicar).length }} e lançar {{ itens.filter(i => i.acao !== 'nada').length }} conta(s)
        </v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>

<script setup lang="ts">
import { ref, computed } from 'vue'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'

const emit = defineEmits<{ publicado: [comp: string] }>()
const auth = useAuthStore()
const notif = useNotifStore()
const tipos = ['Mensal', 'Adiantamento', '13º 1ª parcela', '13º 2ª parcela', 'Férias', 'Rescisão']
const aberto = ref(false); const lendo = ref(false); const salvando = ref(false); const lido = ref(false); const ocr = ref(false)
const arquivo = ref<any>(null); const linhas = ref<any[]>([]); const pessoas = ref<any[]>([])
const tipo = ref('Mensal'); const comp = ref(''); const vencimento = ref('')
const contas = ref<any[]>([]); const publicados = ref<any[]>([])
const pdf = computed<File | null>(() => (Array.isArray(arquivo.value) ? arquivo.value[0] : arquivo.value) ?? null)
const brl = (v: any) => Number(v ?? 0).toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const num = (s: any) => { const n = Number(String(s ?? '').replace(/[^\d,.-]/g, '').replace(/\.(?=\d{3}(\D|$))/g, '').replace(',', '.')); return isFinite(n) ? Math.round(n * 100) / 100 : 0 }
const hoje = () => new Date().toLocaleDateString('sv-SE', { timeZone: 'America/Sao_Paulo' })
const erro = (e: any, m: string) => notif.erro(e?.response?.data?.mensagem ?? m)

const semPessoa = computed(() => linhas.value.filter(l => !l.usuarioId))
const itens = computed(() => linhas.value.filter(l => l.usuarioId).map(l => ({
  paginas: l.paginas, usuarioId: l.usuarioId, liquido: num(l.valor) || null, publicar: l.publicar,
  acao: l.conta === 'criar' || l.conta === 'nada' ? l.conta : 'atualizar', contaId: l.conta === 'criar' || l.conta === 'nada' ? null : l.conta,
})).filter(i => i.publicar || i.acao !== 'nada'))
const total = computed(() => itens.value.filter(i => i.acao !== 'nada').reduce((s, i) => s + (i.liquido ?? 0), 0))

const contasDe = (l: any) => contas.value.filter(c => c.usuarioId === l.usuarioId)
const contaAtual = (l: any) => contas.value.find(c => c.id === l.conta)
const publicado = (l: any) => publicados.value.find(p => p.usuarioId === l.usuarioId)
const opcoes = (l: any) => [
  ...contasDe(l).filter(c => c.aberta).map(c => ({ value: c.id, title: `Atualizar: ${c.descricao.split(' — ')[0]}` })),
  { value: 'criar', title: 'Criar conta nova' }, { value: 'nada', title: 'Não mexer' },
]
function sugerir(l: any) {
  const minhas = contasDe(l)
  // Conta em aberto → atualiza; já paga ou página repetida → não mexe; senão cria
  const repetida = linhas.value.some(x => x !== l && x.usuarioId === l.usuarioId && x.conta && x.conta !== 'nada')
  l.conta = !l.usuarioId || repetida ? 'nada' : minhas.find(c => c.aberta)?.id ?? (minhas.length ? 'nada' : 'criar')
  l.publicar = !!l.usuarioId && !publicado(l)
}
async function carregarContas() {
  if (!comp.value) return
  const [a, m] = comp.value.split('-').map(Number)
  try {
    const r = (await api.get('/rh-extra/holerites/lote/contas', { params: { empresaId: auth.empresaId, ano: a, mes: m, tipo: tipo.value } })).data
    contas.value = r.contas; publicados.value = r.publicados
    linhas.value.forEach(l => { l.conta = null }); linhas.value.forEach(sugerir)
  } catch (e) { erro(e, 'Erro ao buscar as contas.') }
}
async function ler() {
  lendo.value = true; lido.value = false
  try {
    const fd = new FormData(); fd.append('empresaId', auth.empresaId as string); fd.append('arquivo', pdf.value!)
    const r = (await api.post('/rh-extra/holerites/lote/analisar', fd, { timeout: 180000 })).data
    tipo.value = r.tipo; ocr.value = r.ocr; comp.value = r.ano ? `${r.ano}-${String(r.mes).padStart(2, '0')}` : hoje().slice(0, 7)
    linhas.value = r.linhas.map((l: any) => ({ ...l, valor: l.liquido != null ? brl(l.liquido) : '', conta: 'nada', publicar: false }))
    await carregarContas(); lido.value = true
  } catch (e) { erro(e, 'Não consegui ler o PDF.') } finally { lendo.value = false }
}
function verPagina(n: number) { if (pdf.value) window.open(`${URL.createObjectURL(pdf.value)}#page=${n}`, '_blank') }
async function confirmar() {
  if (itens.value.some(i => i.acao === 'criar') && !vencimento.value) { notif.erro('Informe o vencimento das contas novas.'); return }
  salvando.value = true
  try {
    const [a, m] = comp.value.split('-')
    const fd = new FormData()
    fd.append('empresaId', auth.empresaId as string); fd.append('ano', a); fd.append('mes', String(Number(m))); fd.append('tipo', tipo.value)
    if (vencimento.value) fd.append('vencimento', vencimento.value)
    fd.append('itens', JSON.stringify(itens.value)); fd.append('arquivo', pdf.value!)
    const r = (await api.post('/rh-extra/holerites/lote/confirmar', fd, { timeout: 120000 })).data
    notif.ok(`${r.publicados} holerite(s) publicado(s), ${r.criadas} conta(s) criada(s), ${r.atualizadas} atualizada(s)` + (r.provisoesCanceladas ? `, ${r.provisoesCanceladas} provisão(ões) cancelada(s).` : '.'))
    aberto.value = false; emit('publicado', comp.value)
  } catch (e) { erro(e, 'Erro ao publicar.') } finally { salvando.value = false }
}
async function abrir() {
  arquivo.value = null; linhas.value = []; lido.value = false; vencimento.value = hoje(); aberto.value = true
  try {
    const r = (await api.get('/rh-extra/colaboradores', { params: { empresaId: auth.empresaId, inativos: true } })).data
    pessoas.value = r.map((p: any) => ({ ...p, rotulo: p.ativo ? p.nome : `${p.nome} (desligada)` }))
  } catch (e) { erro(e, 'Erro ao carregar as funcionárias.') }
}
defineExpose({ abrir })
</script>
