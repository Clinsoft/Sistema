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
        @update:model-value="carregar" />
      <v-text-field v-model="dia" type="date" label="Dia" variant="outlined" density="compact"
        hide-details style="max-width:170px" @update:model-value="carregar" />
      <v-btn icon="mdi-refresh" variant="tonal" :loading="carregando" @click="carregar" />
    </div>

    <v-alert v-if="!carregando && entregas.length === 0" type="info" variant="tonal" rounded="xl">
      Nenhuma entrega nesse filtro.
    </v-alert>

    <v-row dense>
      <v-col v-for="e in entregas" :key="e.id" cols="12" md="6" lg="4">
        <v-card rounded="xl" elevation="1" class="h-100">
          <v-card-text class="pa-4">
            <div class="d-flex align-center mb-2">
              <v-chip :color="corStatus(e.status)" size="small" variant="tonal" label>{{ labelStatus(e.status) }}</v-chip>
              <v-spacer />
              <span class="text-caption text-medium-emphasis">Pedido {{ e.numero }} · {{ fmtHora(e.dataHora) }}</span>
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

            <div class="d-flex ga-2 mt-3">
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
  </div>
</template>

<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'

const auth = useAuthStore()
const notif = useNotifStore()

const entregas = ref<any[]>([])
const carregando = ref(false)
const salvando = ref<string | null>(null)
const dia = ref(new Date().toISOString().slice(0, 10))
const statusFiltro = ref<string | null>(null)
const statusOpcoes = [
  { label: 'Todas', valor: null },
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

async function carregar() {
  carregando.value = true
  try {
    const r = await api.get('/vendas/entregas', {
      params: { empresaId: auth.empresaId, inicio: dia.value, fim: dia.value, status: statusFiltro.value || undefined },
    })
    entregas.value = r.data ?? []
  } catch { entregas.value = [] }
  finally { carregando.value = false }
}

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

onMounted(carregar)
</script>
