<template>
  <v-dialog :model-value="!!atual" persistent max-width="560" scrollable>
    <v-card v-if="atual">
      <v-card-title class="d-flex align-center ga-2"><v-icon icon="mdi-bullhorn-outline" color="primary" /> Comunicado da empresa</v-card-title>
      <v-card-subtitle>{{ atual.criadoEm }}{{ atual.criadoPor ? ` · ${atual.criadoPor}` : '' }}</v-card-subtitle>
      <v-card-text>
        <div class="text-h6 mb-2">{{ atual.titulo }}</div>
        <div style="white-space: pre-wrap">{{ atual.texto }}</div>
      </v-card-text>
      <v-card-actions>
        <v-btn variant="text" @click="adiar">Ler depois</v-btn>
        <v-spacer />
        <v-btn color="primary" variant="flat" :loading="enviando" @click="ciente">Li e estou ciente</v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>

<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'

const auth = useAuthStore()
const pendentes = ref<any[]>([])
const adiados = ref<string[]>([])
const enviando = ref(false)
const atual = computed(() => pendentes.value.find(p => !adiados.value.includes(p.id)) ?? null)

async function carregar() {
  if (!auth.empresaId) return
  try { pendentes.value = (await api.get('/meu-rh/comunicados-pendentes', { params: { empresaId: auth.empresaId } })).data } catch { pendentes.value = [] }
}
function adiar() { if (atual.value) adiados.value = [...adiados.value, atual.value.id] }
async function ciente() {
  if (!atual.value) return
  enviando.value = true
  try { await api.post(`/meu-rh/comunicados/${atual.value.id}/ciente`); await carregar() } catch { /* tenta depois */ }
  finally { enviando.value = false }
}
onMounted(carregar)
</script>
