<template>
  <v-dialog :model-value="!!atual" persistent max-width="560" scrollable>
    <v-card v-if="atual">
      <v-card-title class="d-flex align-center ga-2">
        <v-icon icon="mdi-calendar-check" color="teal" />
        {{ atual.alterada ? 'Sua escala foi alterada' : 'Sua escala de trabalho' }} — {{ atual.nomeMes }}
      </v-card-title>
      <v-card-text>
        <p class="mb-3">
          {{ atual.alterada
            ? 'A gestão alterou a sua escala deste mês. Confira os dias e horários abaixo e confirme a ciência da nova versão.'
            : 'Confira os seus dias de trabalho, folgas e horários do mês e confirme que está ciente.' }}
        </p>
        <div class="linhas">
          <div v-for="l in atual.linhas" :key="l" :class="{ folga: /— Folga|— Feriado/.test(l) }">{{ l }}</div>
        </div>
        <p class="text-caption text-medium-emphasis mt-3">
          Ao confirmar, ficam registrados a data, a hora e o computador de onde você confirmou. Se tiver
          dúvida ou alguma data não der para você, fale com a gestão antes de confirmar.
        </p>
      </v-card-text>
      <v-card-actions>
        <v-btn variant="text" @click="adiar">Ver depois</v-btn>
        <v-spacer />
        <v-btn color="teal" variant="flat" prepend-icon="mdi-check" :loading="enviando" @click="aceitar">
          Li e estou ciente da minha escala
        </v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>

<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'

type Pend = { ano: number; mes: number; nomeMes: string; hash: string; linhas: string[]; alterada: boolean }
const auth = useAuthStore()
const notif = useNotifStore()
const pendentes = ref<Pend[]>([])
const adiados = ref<string[]>((() => { try { return JSON.parse(sessionStorage.getItem('escalaAdiada') ?? '[]') } catch { return [] } })())
const atual = computed(() => pendentes.value.find(p => !adiados.value.includes(p.hash)) ?? null)
const enviando = ref(false)

async function carregar() {
  if (!auth.empresaId) return
  try { pendentes.value = (await api.get('/escala/aceite/pendentes', { params: { empresaId: auth.empresaId } })).data }
  catch { pendentes.value = [] }
}
function adiar() {
  if (!atual.value) return
  adiados.value = [...adiados.value, atual.value.hash]
  try { sessionStorage.setItem('escalaAdiada', JSON.stringify(adiados.value)) } catch { /* sem storage */ }
}
async function aceitar() {
  if (!atual.value) return
  enviando.value = true
  try {
    await api.post('/escala/aceite', { empresaId: auth.empresaId, ano: atual.value.ano, mes: atual.value.mes, hash: atual.value.hash })
    notif.ok('Ciência da escala registrada. Obrigada!')
    pendentes.value = pendentes.value.filter(p => p !== atual.value)
  } catch (e: any) {
    notif.erro(e?.response?.data?.mensagem ?? 'Erro ao registrar.')
    await carregar()
  } finally { enviando.value = false }
}
onMounted(carregar)
defineExpose({ carregar })
</script>

<style scoped>
.linhas { font-size: 13px; line-height: 1.7; font-variant-numeric: tabular-nums; max-height: 46vh; overflow-y: auto;
  border: 1px solid rgba(128,128,128,.25); border-radius: 6px; padding: 8px 12px; }
.folga { opacity: .6; }
</style>
