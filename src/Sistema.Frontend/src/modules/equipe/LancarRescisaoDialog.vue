<template>
  <v-dialog v-model="aberto" max-width="520">
    <v-card v-if="pessoa">
      <v-card-title>Lançar rescisão — {{ pessoa.nome }}</v-card-title>
      <v-card-text>
        <v-alert v-if="pessoa.existente" type="success" variant="tonal" density="compact">
          Já está em Contas a Pagar: <b>{{ pessoa.existente.descricao }}</b>, R$ {{ fmt(pessoa.existente.valorOriginal) }},
          vencimento {{ fmtD(pessoa.existente.vencimento) }}.
        </v-alert>
        <template v-else>
          <div class="text-body-2 text-medium-emphasis mb-3">
            Digite os valores que o contador mandou.<template v-if="pessoa.loja"> Loja: <b>{{ pessoa.loja }}</b>.</template>
          </div>
          <v-text-field v-model.number="form.liquido" type="number" min="0" step="0.01" prefix="R$" label="Valor líquido da rescisão" density="compact" autofocus />
          <v-text-field v-model="form.vencimento" type="date" label="Pagar até" density="compact"
            :hint="pessoa.prazo ? `Prazo legal: ${fmtD(pessoa.prazo)}` : ''" persistent-hint class="mb-3" />
          <v-text-field v-model.number="form.fgts" type="number" min="0" step="0.01" prefix="R$" label="Guia do FGTS (se houver)" density="compact" />
          <v-text-field v-if="form.fgts" v-model="form.vencimentoFgts" type="date" label="Vencimento da guia do FGTS" density="compact" />
        </template>
      </v-card-text>
      <v-card-actions>
        <v-spacer />
        <v-btn variant="text" @click="aberto = false">Fechar</v-btn>
        <v-btn v-if="pessoa.existente" color="primary" variant="flat" to="/financeiro/contas-pagar">Abrir Contas a Pagar</v-btn>
        <v-btn v-else color="primary" variant="flat" :loading="salvando" :disabled="!(form.liquido > 0) || !form.vencimento || (form.fgts > 0 && !form.vencimentoFgts)" @click="salvar">Lançar em Contas a Pagar</v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>

<script setup lang="ts">
import { ref } from 'vue'
import api from '@/composables/useApi'
import { useNotifStore } from '@/stores/notif'

const emit = defineEmits<{ salvo: [] }>()
const notif = useNotifStore()
const aberto = ref(false)
const salvando = ref(false)
const pessoa = ref<any>(null)
const form = ref<any>({})
let usuarioId = ''
const fmt = (v: number) => (v ?? 0).toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const fmtD = (s: string) => s ? s.slice(0, 10).split('-').reverse().join('/') : ''

async function abrir(id: string) {
  usuarioId = id
  try {
    pessoa.value = (await api.get(`/rescisao/contador/${id}`)).data
    form.value = { liquido: null, vencimento: pessoa.value.prazo ?? '', fgts: null, vencimentoFgts: pessoa.value.prazo ?? '' }
    aberto.value = true
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao abrir a rescisão.') }
}
async function salvar() {
  salvando.value = true
  try {
    const f = form.value
    await api.post('/rescisao/lancar-contador', { usuarioId, liquido: f.liquido, vencimento: f.vencimento,
      fgts: f.fgts || null, vencimentoFgts: f.fgts ? f.vencimentoFgts : null })
    notif.ok('Rescisão lançada em Contas a Pagar.')
    aberto.value = false
    emit('salvo')
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao lançar.') }
  finally { salvando.value = false }
}
defineExpose({ abrir })
</script>
