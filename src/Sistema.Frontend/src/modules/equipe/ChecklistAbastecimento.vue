<template>
  <div>
    <div class="d-flex align-center mb-1">
      <span class="text-caption">Checklist de hoje ({{ feitos }}/{{ itens.length }})</span>
      <v-spacer />
      <v-btn size="x-small" variant="text" @click="limpar">Desmarcar tudo</v-btn>
    </div>
    <div v-for="g in grupos" :key="g.titulo" class="mb-2">
      <div class="text-caption font-weight-bold text-uppercase mt-1">{{ g.titulo }}</div>
      <v-checkbox v-for="i in g.itens" :key="i" v-model="marcados" :value="i" :label="i"
        density="compact" hide-details color="teal" class="ck" />
    </div>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, watch } from 'vue'

// Rotina de abastecimento e reposição (Manual de Operação EcoGranel — Abastecimento e FEFO).
const grupos = [
  { titulo: 'Abertura (antes do movimento)', itens: [
    'Percorrer a loja e anotar potes de granel abaixo de 1/3',
    'Conferir gôndolas e geladeira: falta de produto ou buraco na prateleira',
  ] },
  { titulo: 'Granel (potes de acrílico)', itens: [
    'Reabastecer os potes baixos com o produto do estoque',
    'FEFO: validade mais próxima sai primeiro — nunca misturar lote novo por baixo do antigo',
    'Pote limpo e seco antes de completar; sempre tampado no final',
    'Conferir a etiqueta do pote (nome e preço) e se está bem visível',
  ] },
  { titulo: 'Embalados', itens: [
    'Repor gôndolas e alinhar a frente dos produtos (rótulo virado para o cliente)',
    'Mais antigo na frente, mais novo atrás (FEFO)',
    'Conferir etiqueta de preço da gôndola em cada produto reposto',
  ] },
  { titulo: 'Validade e estoque', itens: [
    'Separar produtos vencendo nos próximos 30 dias e avisar a gestão (oferta)',
    'Retirar vencidos/avariados e lançar a perda no sistema',
    'Fazer a requisição de compra do que acabou ou está acabando no estoque',
  ] },
  { titulo: 'Fechamento da reposição', itens: [
    'Organizar o estoque/depósito e descartar caixas vazias',
    'Limpar respingos e farelos da área abastecida',
  ] },
]
const itens = grupos.flatMap(g => g.itens)

const hoje = new Date()
const chave = `checklist-abastecimento-${hoje.getFullYear()}-${hoje.getMonth() + 1}-${hoje.getDate()}`
const ler = (): string[] => { try { return JSON.parse(localStorage.getItem(chave) ?? '[]') } catch { return [] } }
const marcados = ref<string[]>(ler())
watch(marcados, v => { try { localStorage.setItem(chave, JSON.stringify(v)) } catch { /* sem storage */ } }, { deep: true })
const feitos = computed(() => marcados.value.filter(m => itens.includes(m)).length)
function limpar() { marcados.value = [] }
</script>

<style scoped>
.ck :deep(.v-label) { font-size: 13px; opacity: 1; }
</style>
