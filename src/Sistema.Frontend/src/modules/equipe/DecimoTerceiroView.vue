<template>
  <div class="pa-4">
    <div class="d-flex flex-wrap align-center ga-3 mb-3">
      <div>
        <div class="text-h5 font-weight-bold">13º salário</div>
        <div class="text-caption text-medium-emphasis">Previsão por colaboradora e por loja · 1ª parcela até 30/11 (sem descontos) · 2ª até 20/12 (com INSS)</div>
      </div>
      <v-spacer />
      <v-text-field v-model.number="ano" type="number" label="Ano" density="compact" hide-details style="max-width: 110px" @update:model-value="carregar" />
    </div>

    <v-alert type="warning" variant="tonal" density="compact" class="mb-3 text-body-2">
      Previsão para o caixa — <b>não substitui o cálculo do contador</b>. A 1ª parcela mostra o que já foi lançado/pago (inclusive lançado à mão);
      ao lançar a 2ª, as provisões mensais de 13º ainda em aberto são canceladas para não contar em dobro. Não inclui médias de horas extras/comissões nem faltas injustificadas
      (mês com mais de 15 faltas perde o avo). Avos: mês com 15 dias ou mais trabalhados conta 1/12.
    </v-alert>

    <v-row v-if="dados" class="mb-2" dense>
      <v-col cols="6" md="2"><v-card variant="tonal" class="pa-3"><div class="text-caption">13º bruto</div><div class="text-h6">{{ brl(dados.total.bruto) }}</div></v-card></v-col>
      <v-col cols="6" md="2"><v-card variant="tonal" class="pa-3"><div class="text-caption">1ª parcela</div><div class="text-h6">{{ brl(dados.total.parcela1) }}</div></v-card></v-col>
      <v-col cols="6" md="2"><v-card variant="tonal" class="pa-3"><div class="text-caption">2ª parcela (líquida)</div><div class="text-h6">{{ brl(dados.total.parcela2) }}</div></v-card></v-col>
      <v-col cols="6" md="2"><v-card variant="tonal" class="pa-3"><div class="text-caption">INSS a recolher</div><div class="text-h6">{{ brl(dados.total.inss) }}</div></v-card></v-col>
      <v-col cols="6" md="2"><v-card variant="tonal" class="pa-3"><div class="text-caption">FGTS 8%</div><div class="text-h6">{{ brl(dados.total.fgts) }}</div></v-card></v-col>
      <v-col cols="6" md="2"><v-card variant="tonal" color="primary" class="pa-3"><div class="text-caption">Custo total</div><div class="text-h6">{{ brl(dados.total.custo) }}</div></v-card></v-col>
    </v-row>

    <div v-if="dados" class="d-flex flex-wrap ga-2 mb-3">
      <v-btn color="primary" variant="flat" prepend-icon="mdi-cash-plus" :loading="lancando === 1" :disabled="!pend1" @click="lancar(1)">
        Lançar 1ª parcela em Contas a Pagar {{ pend1 ? `(${pend1})` : '✔' }}
      </v-btn>
      <v-btn color="primary" variant="flat" prepend-icon="mdi-cash-plus" :loading="lancando === 2" :disabled="!pend2" @click="lancar(2)">
        Lançar 2ª parcela + INSS + FGTS {{ pend2 ? `(${pend2})` : '✔' }}
      </v-btn>
    </div>

    <v-card v-if="dados?.porLoja?.length" variant="outlined" class="mb-3">
      <v-card-title class="text-subtitle-1">Por loja</v-card-title>
      <v-table density="compact">
        <thead><tr><th>Loja</th><th class="text-right">Bruto</th><th class="text-right">1ª parcela</th><th class="text-right">2ª parcela</th><th class="text-right">INSS</th><th class="text-right">FGTS</th><th class="text-right">Custo</th></tr></thead>
        <tbody>
          <tr v-for="l in dados.porLoja" :key="l.loja">
            <td>{{ l.loja }}</td><td class="text-right">{{ brl(l.bruto) }}</td><td class="text-right">{{ brl(l.parcela1) }}</td><td class="text-right">{{ brl(l.parcela2) }}</td>
            <td class="text-right">{{ brl(l.inss) }}</td><td class="text-right">{{ brl(l.fgts) }}</td><td class="text-right font-weight-bold">{{ brl(l.custo) }}</td>
          </tr>
        </tbody>
      </v-table>
    </v-card>

    <v-card variant="outlined">
      <v-card-title class="text-subtitle-1">Por colaboradora</v-card-title>
      <v-progress-linear v-if="carregando" indeterminate />
      <v-table density="compact">
        <thead><tr><th>Colaboradora</th><th>Loja</th><th class="text-right">Salário</th><th class="text-center">Avos</th><th class="text-right">Bruto</th><th class="text-right">1ª parcela (paga)</th><th class="text-right">INSS</th><th class="text-right">2ª parcela (a pagar)</th><th class="text-right">FGTS</th><th>Lançado</th></tr></thead>
        <tbody>
          <tr v-for="l in dados?.linhas ?? []" :key="l.usuarioId">
            <td>{{ l.nome }}<div v-if="l.obs" class="text-caption text-medium-emphasis">{{ l.obs }}</div></td><td>{{ l.loja }}</td><td class="text-right">{{ brl(l.salario) }}</td><td class="text-center">{{ l.avos }}/12</td>
            <td class="text-right">{{ brl(l.bruto) }}</td><td class="text-right">{{ brl(l.parcela1) }}</td><td class="text-right text-error">{{ brl(l.inss) }}</td>
            <td class="text-right font-weight-bold">{{ brl(l.parcela2) }}</td><td class="text-right">{{ brl(l.fgts) }}</td>
            <td>
              <v-chip size="x-small" :color="l.lancada1 ? 'success' : 'grey'" variant="tonal" class="mr-1">1ª</v-chip>
              <v-chip size="x-small" :color="l.lancada2 ? 'success' : 'grey'" variant="tonal">2ª</v-chip>
            </td>
          </tr>
          <tr v-if="!carregando && !dados?.linhas?.length"><td colspan="10" class="text-center text-medium-emphasis">Nenhuma colaboradora com salário e admissão cadastrados.</td></tr>
        </tbody>
      </v-table>
    </v-card>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'

const auth = useAuthStore()
const notif = useNotifStore()
const ano = ref(new Date().getFullYear())
const dados = ref<any>(null)
const carregando = ref(false)
const lancando = ref(0)
const brl = (v: number) => (v ?? 0).toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' })
const pend1 = computed(() => dados.value?.linhas?.filter((l: any) => !l.lancada1).length ?? 0)
const pend2 = computed(() => dados.value?.linhas?.filter((l: any) => !l.lancada2).length ?? 0)

async function carregar() {
  carregando.value = true
  try { dados.value = (await api.get('/rh-extra/13', { params: { empresaId: auth.empresaId, ano: ano.value } })).data }
  catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao carregar.') }
  finally { carregando.value = false }
}
async function lancar(parcela: number) {
  if (!confirm(`Lançar a ${parcela}ª parcela do 13º em Contas a Pagar para ${parcela === 1 ? pend1.value : pend2.value} colaboradora(s)?`)) return
  lancando.value = parcela
  try {
    const r = (await api.post('/rh-extra/13/lancar', { empresaId: auth.empresaId, ano: ano.value, parcela })).data
    notif.ok(`${r.contas} conta(s) lançada(s) em Contas a Pagar.` + (r.provisoesCanceladas ? ` ${r.provisoesCanceladas} provisão(ões) de 13º em aberto cancelada(s) — substituídas pelo valor real.` : ''))
    await carregar()
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao lançar.') }
  finally { lancando.value = 0 }
}
onMounted(carregar)
</script>
