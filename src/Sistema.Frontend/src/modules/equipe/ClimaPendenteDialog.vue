<template>
  <v-dialog :model-value="!!pesquisa && !adiada" persistent max-width="600" scrollable>
    <v-card v-if="pesquisa">
      <v-card-title class="d-flex align-center ga-2">
        <v-icon icon="mdi-weather-partly-cloudy" color="primary" /> {{ pesquisa.titulo }}
      </v-card-title>
      <v-card-text>
        <v-alert type="info" variant="tonal" density="compact" class="mb-3">
          Sua resposta é <b>anônima</b>: o sistema guarda só que você respondeu, não o que você respondeu.
          Seja sincera — é assim que a gente melhora. Aberta até {{ fmtD(pesquisa.fim) }}.
        </v-alert>
        <div class="text-caption text-medium-emphasis mb-1">1 = discordo totalmente · 5 = concordo totalmente</div>
        <div v-for="q in PERGUNTAS_CLIMA" :key="q.k" class="d-flex align-center flex-wrap">
          <div class="text-body-2 flex-grow-1">{{ q.t }}</div>
          <v-rating v-model="resp[q.k]" length="5" density="compact" color="amber-darken-2" hover />
        </div>
        <v-textarea v-model="comentario" label="O que mais te ajudaria a trabalhar melhor ou mais feliz? (opcional)" rows="3" auto-grow
          density="compact" class="mt-2" counter="2000" />
      </v-card-text>
      <v-card-actions>
        <v-btn variant="text" @click="adiar">Responder depois</v-btn>
        <v-spacer />
        <v-btn color="primary" variant="flat" :loading="enviando" :disabled="!completo" @click="enviar">Enviar</v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>

<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'
import { PERGUNTAS_CLIMA } from './rhPerguntas'

const auth = useAuthStore()
const notif = useNotifStore()
const pesquisa = ref<any>(null)
const resp = ref<Record<string, number>>({})
const comentario = ref('')
const enviando = ref(false)
const adiada = ref(false)
const fmtD = (s: string) => s ? s.slice(0, 10).split('-').reverse().join('/') : ''
const completo = computed(() => PERGUNTAS_CLIMA.every(q => resp.value[q.k] >= 1))

async function carregar() {
  if (!auth.empresaId) return
  try {
    pesquisa.value = (await api.get('/rh-form/clima/minha', { params: { empresaId: auth.empresaId } })).data || null
    adiada.value = !!pesquisa.value && sessionStorage.getItem('climaAdiado') === pesquisa.value.id
  } catch { pesquisa.value = null }
}
function adiar() {
  adiada.value = true
  try { sessionStorage.setItem('climaAdiado', pesquisa.value.id) } catch { /* sem storage */ }
}
async function enviar() {
  enviando.value = true
  try {
    await api.post(`/rh-form/clima/${pesquisa.value.id}/responder`, { empresaId: auth.empresaId, respostas: resp.value, comentario: comentario.value })
    notif.ok('Obrigada! Resposta enviada.')
    pesquisa.value = null
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao enviar.') }
  finally { enviando.value = false }
}
onMounted(carregar)
</script>
