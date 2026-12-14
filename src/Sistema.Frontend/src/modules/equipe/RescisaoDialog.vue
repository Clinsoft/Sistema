<template>
  <v-dialog v-model="aberto" max-width="760" scrollable>
    <v-card v-if="colab">
      <v-card-title class="d-flex align-center ga-2">
        <v-icon icon="mdi-calculator-variant-outline" color="amber-darken-3" /> Prever rescisão — {{ colab.nome }}
      </v-card-title>
      <v-card-text>
        <v-row dense>
          <v-col cols="12" sm="6">
            <v-select v-model="form.tipo" :items="tipos" item-title="t" item-value="v" label="Tipo de saída" density="compact" />
          </v-col>
          <v-col cols="12" sm="6">
            <v-text-field v-model="form.dataSaida" type="date" label="Último dia trabalhado" density="compact" />
          </v-col>
          <v-col v-if="form.tipo !== 'FimExperiencia'" cols="12" sm="6">
            <v-select v-model="form.aviso" :items="avisosOpc" item-title="t" item-value="v" label="Aviso prévio" density="compact" />
          </v-col>
          <v-col cols="12" sm="3">
            <v-text-field v-model.number="form.feriasVencidas" type="number" min="0" max="2" label="Férias vencidas (períodos)"
              density="compact" hint="Períodos de 12 meses já completos e não tirados" persistent-hint />
          </v-col>
          <v-col cols="12" sm="3">
            <v-text-field v-model="form.fimExperiencia" type="date" label="Fim da experiência" density="compact"
              hint="Padrão 45+45 dias" persistent-hint />
          </v-col>
        </v-row>
        <div class="d-flex justify-end mt-2">
          <v-btn color="primary" variant="flat" prepend-icon="mdi-calculator" :loading="calculando" @click="calcular">Calcular</v-btn>
        </div>

        <template v-if="res">
          <v-divider class="my-3" />
          <div class="text-caption text-medium-emphasis mb-2">
            Salário R$ {{ fmt(res.salario) }} · admissão {{ fmtD(res.admissao) }} · {{ res.anosCasa }} ano(s) de casa
            <span v-if="res.emExperiencia"> · <b>em contrato de experiência</b> (até {{ fmtD(res.fimExperiencia) }})</span>
            <span v-if="res.projecao !== form.dataSaida"> · projeção do aviso até {{ fmtD(res.projecao) }}</span>
          </div>
          <v-table density="compact">
            <thead><tr><th>Verba</th><th>Ref.</th><th class="text-right">Valor</th></tr></thead>
            <tbody>
              <tr v-for="l in res.linhas" :key="l.descricao">
                <td>{{ l.descricao }}</td><td class="text-medium-emphasis">{{ l.referencia }}</td>
                <td class="text-right" :class="l.natureza === 'desconto' ? 'text-error' : ''">
                  {{ l.natureza === 'desconto' ? '− ' : '' }}R$ {{ fmt(l.valor) }}
                </td>
              </tr>
              <tr class="font-weight-bold"><td colspan="2">Total de proventos</td><td class="text-right">R$ {{ fmt(res.proventos) }}</td></tr>
              <tr class="font-weight-bold"><td colspan="2">Total de descontos</td><td class="text-right text-error">− R$ {{ fmt(res.descontos) }}</td></tr>
              <tr class="font-weight-bold text-success" style="font-size:1.05rem"><td colspan="2">LÍQUIDO A PAGAR À COLABORADORA</td><td class="text-right">R$ {{ fmt(res.liquido) }}</td></tr>
            </tbody>
          </v-table>

          <v-card variant="tonal" color="amber-darken-3" class="pa-3 mt-3">
            <div class="font-weight-bold mb-1">Custo para a empresa</div>
            <div class="text-body-2">FGTS 8% rescisório: R$ {{ fmt(res.empresa.fgtsRescisorio) }}</div>
            <div v-if="res.empresa.multaFgts" class="text-body-2">
              Multa do FGTS (estimada sobre saldo de ~R$ {{ fmt(res.empresa.saldoFgtsEstimado) }}): R$ {{ fmt(res.empresa.multaFgts) }}
            </div>
            <div class="text-body-2">INSS retido a recolher: R$ {{ fmt(res.empresa.inssRecolher) }}</div>
            <div class="font-weight-bold mt-1">Total que sai do caixa: R$ {{ fmt(res.empresa.custoTotal) }}</div>
            <div class="text-caption mt-1">Pagamento até <b>{{ fmtD(res.vencimento) }}</b> (10 dias após a saída).</div>
          </v-card>

          <div class="text-body-2 mt-3"><v-icon size="small">mdi-information-outline</v-icon> {{ res.direitos }}</div>
          <v-alert v-for="a in res.avisos" :key="a" type="warning" variant="tonal" density="compact" class="mt-2">{{ a }}</v-alert>
          <div class="text-caption text-medium-emphasis mt-3">
            Previsão para planejamento. Não inclui horas extras, adicionais, faltas descontadas, médias variáveis nem IRRF.
            O valor oficial é o do contador.
          </div>
        </template>
      </v-card-text>
      <v-card-actions>
        <v-btn variant="text" @click="aberto = false">Fechar</v-btn>
        <v-spacer />
        <v-btn v-if="res" color="amber-darken-3" variant="flat" prepend-icon="mdi-cash-minus" :loading="lancando" @click="lancar">
          Lançar em Contas a Pagar
        </v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>

<script setup lang="ts">
import { ref, watch } from 'vue'
import api from '@/composables/useApi'
import { useNotifStore } from '@/stores/notif'

const notif = useNotifStore()
const aberto = ref(false)
const colab = ref<{ id: string; nome: string } | null>(null)
const res = ref<any>(null)
const calculando = ref(false)
const lancando = ref(false)
const hoje = new Date().toISOString().slice(0, 10)
const form = ref({ tipo: 'PedidoDemissao', dataSaida: hoje, aviso: 'Trabalhado', feriasVencidas: 0, fimExperiencia: '' })
const tipos = [
  { v: 'PedidoDemissao', t: 'Pedido de demissão' },
  { v: 'SemJustaCausa', t: 'Dispensa sem justa causa' },
  { v: 'FimExperiencia', t: 'Fim do contrato de experiência' },
  { v: 'Acordo', t: 'Acordo (art. 484-A)' },
]
const avisosOpc = [
  { v: 'Trabalhado', t: 'Trabalhado' },
  { v: 'Indenizado', t: 'Indenizado (empresa paga sem trabalhar)' },
  { v: 'NaoCumprido', t: 'Não cumprido pela colaboradora (desconta)' },
  { v: 'Dispensado', t: 'Dispensado pela empresa (sem desconto)' },
]
const fmt = (v: number) => (v ?? 0).toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const fmtD = (s: string) => s ? s.slice(0, 10).split('-').reverse().join('/') : ''

function abrir(c: { id: string; nome: string }) {
  colab.value = c; res.value = null
  form.value = { tipo: 'PedidoDemissao', dataSaida: hoje, aviso: 'Trabalhado', feriasVencidas: 0, fimExperiencia: '' }
  aberto.value = true
}
watch(form, () => { res.value = null }, { deep: true })

const payload = () => ({ usuarioId: colab.value!.id, tipo: form.value.tipo, dataSaida: form.value.dataSaida,
  aviso: form.value.tipo === 'FimExperiencia' ? 'Trabalhado' : form.value.aviso,
  feriasVencidas: Number(form.value.feriasVencidas) || 0, fimExperiencia: form.value.fimExperiencia || null })

async function calcular() {
  calculando.value = true
  try { res.value = (await api.post('/rescisao/prever', payload())).data }
  catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao calcular.') }
  finally { calculando.value = false }
}
async function lancar() {
  if (!confirm('Lançar esta previsão de rescisão em Contas a Pagar (líquido + FGTS), na loja da colaboradora?')) return
  lancando.value = true
  try {
    const r = await api.post('/rescisao/lancar', payload())
    notif.ok(`Rescisão lançada em Contas a Pagar (${r.data.contas} conta(s)).`)
    aberto.value = false
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao lançar.') }
  finally { lancando.value = false }
}
defineExpose({ abrir })
</script>
