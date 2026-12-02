<template>
  <div>
    <div class="d-flex align-center mb-4 flex-wrap ga-2">
      <div>
        <div class="text-h5 font-weight-bold">Entregas</div>
        <div class="text-caption text-medium-emphasis">Pedidos de entrega (tele-entrega) — acompanhe e dê baixa</div>
      </div>
      <v-spacer />
      <v-select v-model="statusFiltro" :items="statusOpcoes" item-title="label" item-value="valor"
        label="Status" variant="outlined" density="compact" hide-details style="max-width:200px"
        @update:model-value="() => carregar()" />
      <v-text-field v-model="dia" type="date" label="Dia" variant="outlined" density="compact"
        hide-details style="max-width:170px" @update:model-value="() => carregar()" />
      <v-btn icon="mdi-refresh" variant="tonal" :loading="carregando" @click="() => carregar()" />
    </div>

    <v-alert v-if="!carregando && entregas.length === 0" type="info" variant="tonal" rounded="xl">
      Nenhuma entrega nesse filtro.
    </v-alert>

    <v-row dense>
      <v-col v-for="e in entregas" :key="e.id" cols="12" md="6" lg="4">
        <v-card rounded="xl" elevation="1" class="h-100" :class="{ 'ent-recem-pago': recemPagos.has(e.id) }">
          <v-card-text class="pa-4">
            <div class="d-flex align-center mb-2 ga-1">
              <v-chip v-if="e.aguardandoPagamento" color="orange-darken-2" size="small" variant="tonal" label>
                <v-icon start size="14">mdi-timer-sand</v-icon>Aguardando pagamento
              </v-chip>
              <template v-else>
                <v-chip :color="corStatus(e.status)" size="small" variant="tonal" label>{{ labelStatus(e.status) }}</v-chip>
                <v-chip v-if="e.pagoOnline" color="success" size="small" variant="flat" label>
                  <v-icon start size="14">mdi-check-decagram</v-icon>Pago {{ e.cobrancaMetodo === 'Pix' ? 'no Pix' : 'no link' }}
                </v-chip>
              </template>
              <v-spacer />
              <span class="text-caption text-medium-emphasis">Pedido {{ e.numero }} · {{ fmtHora(e.dataHora) }}</span>
            </div>

            <div v-if="e.loja" class="text-caption font-weight-bold text-deep-orange mb-1">
              <v-icon size="14" color="deep-orange">mdi-store</v-icon> {{ e.loja }}
            </div>
            <div class="text-body-1 font-weight-bold">{{ e.entregaNome || 'Cliente não informado' }}</div>
            <div v-if="e.entregaTelefone" class="text-body-2">
              <v-icon size="14">mdi-phone-outline</v-icon> {{ e.entregaTelefone }}
              <a v-if="zap(e.entregaTelefone)" :href="zap(e.entregaTelefone)" target="_blank" class="ml-1 text-success">WhatsApp</a>
            </div>
            <div v-if="e.entregaEndereco" class="text-body-2 text-medium-emphasis mt-1">
              <v-icon size="14">mdi-map-marker-outline</v-icon> {{ e.entregaEndereco }}
            </div>

            <v-divider class="my-3" />
            <div class="d-flex justify-space-between text-body-2">
              <span class="text-medium-emphasis">Produtos</span><span>R$ {{ fmt(e.produtos) }}</span>
            </div>
            <div class="d-flex justify-space-between text-body-2">
              <span class="text-medium-emphasis">Taxa de entrega</span><span>R$ {{ fmt(e.taxaEntrega) }}</span>
            </div>
            <div class="d-flex justify-space-between font-weight-bold">
              <span>Total a receber</span><span class="text-success">R$ {{ fmt(e.valorAReceber) }}</span>
            </div>

            <div v-if="e.aguardandoPagamento" class="text-caption text-medium-emphasis mt-3">
              <v-icon size="14">mdi-information-outline</v-icon>
              <template v-if="e.cobrancaMetodo === 'LinkManual'">
                Link da Rede enviado. Quando a cliente pagar, confira no portal da Rede e clique
                <b>Confirmar pagamento</b> — aí é só imprimir o romaneio e mandar o entregador.
              </template>
              <template v-else>
              {{ e.cobrancaMetodo === 'Cartao' ? 'Link de cartão' : 'Pix' }} enviado. Assim que a cliente pagar,
              o sistema confirma sozinho e avisa aqui — aí é só imprimir o romaneio e mandar o entregador.
              </template>
              <div class="d-flex justify-end ga-1 mt-2">
                <v-btn v-if="e.cobrancaMetodo === 'LinkManual'" size="small" variant="flat" color="success" class="text-none"
                  prepend-icon="mdi-check-circle-outline" :loading="salvando === e.id" @click="pedirConfirmacao(e)">Confirmar pagamento</v-btn>
                <v-btn size="small" variant="text" color="error" class="text-none" prepend-icon="mdi-close-circle-outline"
                  :loading="salvando === e.id" @click="pedirCancelamento(e)">Cancelar cobrança</v-btn>
              </div>
            </div>
            <div v-else class="d-flex ga-2 mt-3">
              <v-btn v-if="e.status === 'Pendente'" color="primary" variant="tonal" size="small" block
                :loading="salvando === e.id" @click="avancar(e, 'SaiuParaEntrega')">
                <v-icon start>mdi-moped</v-icon>Saiu para entrega
              </v-btn>
              <v-btn v-if="e.status === 'SaiuParaEntrega'" color="success" size="small" block
                :loading="salvando === e.id" @click="avancar(e, 'Entregue')">
                <v-icon start>mdi-check</v-icon>Entregue
              </v-btn>
              <v-btn v-if="e.status !== 'Entregue' && e.status !== 'Cancelada'" icon="mdi-printer-outline"
                variant="text" size="small" title="Reimprimir romaneio" @click="imprimirRomaneio(e.id)" />
            </div>
            <div v-if="e.status === 'Entregue'" class="text-caption text-success mt-1">
              <v-icon size="14">mdi-check-circle</v-icon> Entregue
            </div>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>

    <v-dialog v-model="dlgConfirmar" max-width="420">
      <v-card rounded="xl" class="pa-2">
        <v-card-title class="text-h6">Confirmar pagamento?</v-card-title>
        <v-card-text v-if="confirmarAlvo">
          Pedido <b>{{ confirmarAlvo.numero }}</b> — {{ confirmarAlvo.entregaNome || 'Cliente' }} ·
          <b>R$ {{ fmt(confirmarAlvo.valorAReceber) }}</b>.<br><br>
          Só confirme depois de ver o pagamento <b>aprovado no portal da Rede</b>. A venda é finalizada
          (baixa o estoque e emite a NFC-e).
          <div class="text-caption font-weight-bold mt-4 mb-1">Como a cliente pagou?</div>
          <v-btn-toggle v-model="confirmarForma" mandatory color="success" variant="outlined" density="comfortable" divided>
            <v-btn value="CartaoCredito" class="text-none">Crédito</v-btn>
            <v-btn value="CartaoDebito" class="text-none">Débito</v-btn>
            <v-btn value="Pix" class="text-none">Pix</v-btn>
          </v-btn-toggle>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" class="text-none" @click="dlgConfirmar = false">Voltar</v-btn>
          <v-btn color="success" variant="flat" class="text-none" :loading="!!salvando" @click="confirmarPagamento">
            Confirmar pagamento
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="dlgCancelar" max-width="400">
      <v-card rounded="xl" class="pa-2">
        <v-card-title class="text-h6">Cancelar cobrança?</v-card-title>
        <v-card-text v-if="cancelarAlvo">
          Pedido <b>{{ cancelarAlvo.numero }}</b> — {{ cancelarAlvo.entregaNome || 'Cliente' }} ·
          R$ {{ fmt(cancelarAlvo.valorAReceber) }}.<br><br>
          O {{ cancelarAlvo.cobrancaMetodo === 'Pix' ? 'Pix' : 'link' }} deixa de ser acompanhado e o pedido sai desta tela.
          <template v-if="cancelarAlvo.cobrancaMetodo === 'LinkManual'">
            <b>Confira no portal da Rede que a cliente NÃO pagou</b> e desative o link lá também.
          </template>
          <template v-else>
            Antes de cancelar, o sistema confere na Rede: se a cliente já pagou, a venda é <b>confirmada</b> em vez de cancelada.
          </template>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" class="text-none" @click="dlgCancelar = false">Voltar</v-btn>
          <v-btn color="error" variant="flat" class="text-none" :loading="!!salvando" @click="confirmarCancelamento">
            Cancelar cobrança
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>

<script setup lang="ts">
import { ref, watch, onMounted, onBeforeUnmount } from 'vue'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'

const auth = useAuthStore()
const notif = useNotifStore()

const entregas = ref<any[]>([])
const carregando = ref(false)
const salvando = ref<string | null>(null)
// Data LOCAL (toISOString é UTC: depois das 21h já viraria o dia seguinte).
const hojeLocal = () => { const d = new Date(); return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}` }
const dia = ref(hojeLocal())
const statusFiltro = ref<string | null>(null)
const statusOpcoes = [
  { label: 'Todas', valor: null },
  { label: 'Aguardando pagamento', valor: 'AguardandoPagamento' },
  { label: 'Pendentes', valor: 'Pendente' },
  { label: 'Saiu para entrega', valor: 'SaiuParaEntrega' },
  { label: 'Entregues', valor: 'Entregue' },
]

const fmt = (v: number) => (v ?? 0).toLocaleString('pt-BR', { minimumFractionDigits: 2 })
const fmtHora = (v?: string) => v ? new Date(v).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' }) : '—'
const labelStatus = (s: string) => s === 'SaiuParaEntrega' ? 'Saiu p/ entrega' : s
const corStatus = (s: string) => ({ Pendente: 'warning', SaiuParaEntrega: 'primary', Entregue: 'success', Cancelada: 'error' } as any)[s] ?? 'default'
const zap = (tel?: string) => {
  const d = (tel ?? '').replace(/\D/g, '')
  return d.length >= 10 ? `https://wa.me/55${d}` : ''
}

// Pedidos que estavam "aguardando pagamento" na última leitura — para avisar quando pagarem.
let aguardandoAntes = new Set<string>()
const recemPagos = ref(new Set<string>())

async function carregar(silencioso = false) {
  if (!silencioso) carregando.value = true
  try {
    const r = await api.get('/vendas/entregas', {
      params: { empresaId: auth.empresaId, inicio: dia.value, fim: dia.value, status: statusFiltro.value || undefined,
                localEstoqueId: auth.lojaAtualId || undefined },
    })
    const lista: any[] = r.data ?? []
    // Quem estava aguardando e agora está pago → aviso + destaque no card.
    for (const e of lista) {
      if (aguardandoAntes.has(e.id) && !e.aguardandoPagamento && e.pagoOnline) {
        notif.ok(`💰 ${e.entregaNome || 'Cliente'} pagou o pedido ${e.numero} (R$ ${fmt(e.valorAReceber)}) — imprima o romaneio!`)
        tocarAviso()
        recemPagos.value.add(e.id)
      }
    }
    aguardandoAntes = new Set(lista.filter(e => e.aguardandoPagamento).map(e => e.id))
    entregas.value = lista
  } catch { if (!silencioso) entregas.value = [] }
  finally { carregando.value = false }
}

const dlgConfirmar = ref(false)
const confirmarAlvo = ref<any>(null)
const confirmarForma = ref('CartaoCredito')
function pedirConfirmacao(e: any) { confirmarAlvo.value = e; confirmarForma.value = 'CartaoCredito'; dlgConfirmar.value = true }
async function confirmarPagamento() {
  const e = confirmarAlvo.value
  if (!e) return
  salvando.value = e.id
  try {
    await api.post(`/pagamentos/venda/${e.id}/confirmar-manual`, { forma: confirmarForma.value })
    notif.ok(`Pagamento do pedido ${e.numero} confirmado — imprimindo o romaneio.`)
    aguardandoAntes.delete(e.id)
    dlgConfirmar.value = false
    try { await imprimirRomaneio(e.id) } catch { /* segue */ }
    await carregar(true)
  } catch (err: any) { notif.erro(err?.response?.data?.mensagem ?? 'Falha ao confirmar.') }
  finally { salvando.value = null }
}

const dlgCancelar = ref(false)
const cancelarAlvo = ref<any>(null)
function pedirCancelamento(e: any) { cancelarAlvo.value = e; dlgCancelar.value = true }
async function confirmarCancelamento() {
  const e = cancelarAlvo.value
  if (!e) return
  salvando.value = e.id
  try {
    const r = await api.post(`/pagamentos/venda/${e.id}/cancelar-cobranca`)
    if (r.data?.pago) notif.ok(r.data.mensagem)
    else notif.ok('Cobrança cancelada.')
    aguardandoAntes.delete(e.id)
    dlgCancelar.value = false
    await carregar(true)
  } catch (err: any) { notif.erro(err?.response?.data?.mensagem ?? 'Falha ao cancelar.') }
  finally { salvando.value = null }
}

function tocarAviso() {
  try {
    const ctx = new AudioContext()
    ;[0, 0.18].forEach(t => {
      const o = ctx.createOscillator(); const g = ctx.createGain()
      o.frequency.value = 880; g.gain.value = 0.15
      o.connect(g); g.connect(ctx.destination)
      o.start(ctx.currentTime + t); o.stop(ctx.currentTime + t + 0.12)
    })
  } catch { /* navegador sem áudio */ }
}

// Atualiza sozinho a cada 20s (o job do servidor confirma os pagamentos a cada minuto).
let timer: ReturnType<typeof setInterval> | null = null
onBeforeUnmount(() => { if (timer) clearInterval(timer) })

async function avancar(e: any, status: string) {
  salvando.value = e.id
  try {
    await api.post(`/vendas/${e.id}/entrega/status`, { status })
    notif.ok(status === 'Entregue' ? 'Entrega concluída!' : 'Entrega a caminho.')
    await carregar()
  } catch (err: any) { notif.erro(err?.response?.data?.mensagem ?? 'Falha ao atualizar.') }
  finally { salvando.value = null }
}

async function imprimirRomaneio(id: string) {
  try {
    const r = await api.get(`/fiscal/recibo/venda/${id}/romaneio`, { responseType: 'blob' })
    const url = URL.createObjectURL(r.data)
    let iframe = document.getElementById('entrega-print-frame') as HTMLIFrameElement | null
    if (!iframe) {
      iframe = document.createElement('iframe')
      iframe.id = 'entrega-print-frame'
      iframe.style.cssText = 'position:fixed;right:0;bottom:0;width:0;height:0;border:0;'
      document.body.appendChild(iframe)
    }
    iframe.src = url
    iframe.onload = () => setTimeout(() => {
      try { iframe!.contentWindow?.focus(); iframe!.contentWindow?.print() } catch { window.open(url, '_blank') }
      setTimeout(() => URL.revokeObjectURL(url), 60000)
    }, 300)
  } catch { notif.erro('Não foi possível gerar o romaneio.') }
}

// Trocou a loja no topo → recarrega só daquela loja (sem avisos falsos de "pagou").
watch(() => auth.lojaAtualId, () => { aguardandoAntes = new Set(); carregar() })

onMounted(() => {
  carregar()
  timer = setInterval(() => carregar(true), 20000)
})
</script>

<style scoped>
.ent-recem-pago { box-shadow: 0 0 0 3px rgb(var(--v-theme-success)) !important; }
</style>
