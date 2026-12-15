<template>
  <div>
    <div class="d-flex flex-wrap align-center ga-3 mb-3">
      <v-text-field v-model="mes" type="month" label="Mês" density="compact" hide-details style="max-width: 180px" @update:model-value="carregar" />
      <v-select v-model="loja" :items="[{ id: null, nome: 'Todas as lojas' }, ...lojas]" item-title="nome" item-value="id" label="Loja"
        density="compact" hide-details style="max-width: 220px" @update:model-value="carregar" />
      <v-spacer />
      <v-btn variant="tonal" prepend-icon="mdi-file-delimited" :disabled="!dados?.linhas?.length" @click="baixarCsv">Baixar para o contador (CSV)</v-btn>
      <v-btn variant="tonal" prepend-icon="mdi-printer" :disabled="!dados?.linhas?.length" @click="imprimir">Imprimir</v-btn>
    </div>
    <v-alert type="info" variant="tonal" density="compact" class="mb-3 text-body-2">
      Extras e atrasos comparam o ponto com o horário da escala de cada dia. Diferença de até <b>10 min no dia</b> não conta (art. 58 §1º CLT).
      <b>Banco de horas</b> só vale se a convenção coletiva ou acordo escrito permitir — sem isso, extra é paga com 50% e atraso é descontado.
      Feriado trabalhado: <b>dobra</b> (100%) ou folga compensatória (RH → Feriados).
    </v-alert>
    <v-progress-linear v-if="carregando" indeterminate class="mb-2" />
    <div id="resumo-folha">
      <v-table density="compact">
        <thead>
          <tr>
            <th>Colaboradora</th><th>Loja</th><th class="text-right">Trabalhado</th><th class="text-right">Previsto</th>
            <th class="text-right">Extras</th><th class="text-right">Atrasos/saídas</th><th class="text-right">Saldo</th>
            <th class="text-center">Faltas</th><th class="text-center">Atestados</th><th class="text-center">Sem marcação</th><th>Feriados trabalhados</th>
            <th class="text-right">Extras 50% (estim.)</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="l in dados?.linhas ?? []" :key="l.usuarioId">
            <td><b>{{ l.nome }}</b><div v-if="l.impares" class="text-caption text-orange">{{ l.impares }} dia(s) com marcação ímpar — confira</div></td>
            <td>{{ l.loja }}</td>
            <td class="text-right">{{ H(l.trabalhado) }}</td><td class="text-right">{{ H(l.previsto) }}</td>
            <td class="text-right text-success">{{ l.extras ? H(l.extras) : '—' }}</td>
            <td class="text-right text-error">{{ l.atrasos ? H(l.atrasos) : '—' }}</td>
            <td class="text-right font-weight-bold" :class="l.saldo < 0 ? 'text-error' : 'text-success'">{{ H(l.saldo) }}</td>
            <td class="text-center">{{ l.faltas || '—' }}</td><td class="text-center">{{ l.atestados || '—' }}</td>
            <td class="text-center" :class="l.semMarcacao ? 'text-orange' : ''">{{ l.semMarcacao || '—' }}</td>
            <td>
              <v-chip v-for="f in l.feriados" :key="f.data" size="x-small" class="mr-1"
                :color="f.compensacao === 'Dobra' ? 'purple' : f.compensacao === 'Folga' ? 'teal' : 'orange'" variant="tonal">
                {{ fmtD(f.data) }} {{ f.compensacao === 'Dobra' ? 'dobra' : f.compensacao === 'Folga' ? `folga ${fmtD(f.folgaEm)}` : 'a definir' }}
              </v-chip>
              <span v-if="!l.feriados.length">—</span>
            </td>
            <td class="text-right">{{ l.extras ? brl(l.extras / 60 * l.valorHora * 1.5) : '—' }}</td>
          </tr>
          <tr v-if="!carregando && !dados?.linhas?.length"><td colspan="12" class="text-center text-medium-emphasis">Nenhum lançamento de escala ou ponto no mês.</td></tr>
        </tbody>
      </v-table>
    </div>
  </div>
</template>

<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'

const auth = useAuthStore()
const notif = useNotifStore()
const hoje = new Date()
const ant = new Date(hoje.getFullYear(), hoje.getMonth() - (hoje.getDate() <= 10 ? 1 : 0), 1)
const mes = ref(`${ant.getFullYear()}-${String(ant.getMonth() + 1).padStart(2, '0')}`)
const loja = ref<string | null>(null)
const lojas = ref<any[]>([])
const dados = ref<any>(null)
const carregando = ref(false)
const H = (m: number) => `${m < 0 ? '-' : ''}${Math.floor(Math.abs(m) / 60)}h${String(Math.abs(m) % 60).padStart(2, '0')}`
const fmtD = (s: string) => s ? s.slice(5, 10).split('-').reverse().join('/') : ''
const brl = (v: number) => v.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' })

async function carregar() {
  if (!mes.value) return
  const [a, m] = mes.value.split('-').map(Number)
  carregando.value = true
  try {
    if (!lojas.value.length) lojas.value = (await api.get('/locais-estoque', { params: { empresaId: auth.empresaId } })).data?.filter?.((l: any) => l.ativo !== false) ?? []
    dados.value = (await api.get('/ponto/folha', { params: { empresaId: auth.empresaId, ano: a, mes: m, localEstoqueId: loja.value } })).data
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao carregar o resumo.') }
  finally { carregando.value = false }
}
function baixarCsv() {
  const blob = new Blob(['﻿' + dados.value.csv], { type: 'text/csv;charset=utf-8' })
  const a = document.createElement('a'); a.href = URL.createObjectURL(blob); a.download = `ponto-folha-${mes.value}.csv`; a.click()
}
function imprimir() {
  const html = document.getElementById('resumo-folha')?.innerHTML ?? ''
  const w = window.open('', '_blank'); if (!w) return
  w.document.write(`<html><head><title>Resumo do ponto ${mes.value}</title><style>body{font-family:Arial;font-size:11px}table{border-collapse:collapse;width:100%}td,th{border:1px solid #999;padding:3px}</style></head><body><h3>Resumo do ponto para a folha — ${mes.value.split('-').reverse().join('/')}</h3>${html}</body></html>`)
  w.document.close(); w.print()
}
onMounted(carregar)
</script>
