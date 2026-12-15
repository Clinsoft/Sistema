<template>
  <v-dialog :model-value="!!atual" persistent max-width="520">
    <v-card v-if="atual">
      <v-card-title class="d-flex align-center ga-2">
        <v-icon icon="mdi-medical-bag" color="amber-darken-3" /> Envie seu atestado
      </v-card-title>
      <v-card-text>
        <p class="mb-2">
          A gestão registrou <b>atestado médico</b> para você no dia <b>{{ fmtData(atual.data) }}</b> ({{ atual.loja }}).
        </p>
        <p class="mb-3">
          Envie uma <b>foto ou PDF do atestado</b> até <b>{{ fmtPrazo(atual.prazo) }}</b>.
          Se não for enviado no prazo, o dia passa a contar como <b class="text-error">falta</b>.
        </p>
        <v-file-input v-model="arquivo" label="Foto ou PDF do atestado" accept="image/*,.pdf"
          prepend-icon="mdi-camera" density="comfortable" show-size />
      </v-card-text>
      <v-card-actions>
        <v-btn variant="text" @click="adiar">Enviar depois</v-btn>
        <v-spacer />
        <v-btn color="primary" variant="flat" prepend-icon="mdi-upload" :loading="enviando" :disabled="!temArquivo" @click="enviar">
          Enviar atestado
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

type Pend = { data: string; prazo: string; loja: string }
const auth = useAuthStore()
const notif = useNotifStore()
const pendentes = ref<Pend[]>([])
const adiados = ref<string[]>((() => { try { return JSON.parse(sessionStorage.getItem('atestadoAdiado') ?? '[]') } catch { return [] } })())
const atual = computed(() => pendentes.value.find(p => !adiados.value.includes(p.data)) ?? null)
const arquivo = ref<File | File[] | null>(null)
const temArquivo = computed(() => Array.isArray(arquivo.value) ? arquivo.value.length > 0 : !!arquivo.value)
const enviando = ref(false)
const fmtData = (s: string) => s.split('-').reverse().join('/')
const fmtPrazo = (s: string) => new Date(s).toLocaleString('pt-BR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' })

async function carregar() {
  if (!auth.empresaId) return
  try { pendentes.value = (await api.get('/escala/meus-atestados-pendentes', { params: { empresaId: auth.empresaId } })).data }
  catch { pendentes.value = [] }
}
function adiar() {
  if (!atual.value) return
  adiados.value = [...adiados.value, atual.value.data]
  try { sessionStorage.setItem('atestadoAdiado', JSON.stringify(adiados.value)) } catch { /* sem storage */ }
}
async function enviar() {
  const p = atual.value
  const arq = Array.isArray(arquivo.value) ? arquivo.value[0] : arquivo.value
  if (!p || !arq) return
  enviando.value = true
  try {
    const fd = new FormData()
    fd.append('empresaId', auth.empresaId as string); fd.append('data', p.data); fd.append('arquivo', arq)
    await api.post('/escala/meu-atestado', fd)
    notif.ok('Atestado enviado. Obrigada!')
    arquivo.value = null
    await carregar()
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao enviar o atestado.') }
  finally { enviando.value = false }
}
onMounted(carregar)
// Reabre o aviso mesmo após "Enviar depois" (botão do sininho/menu)
async function reabrir() {
  adiados.value = []
  try { sessionStorage.removeItem('atestadoAdiado') } catch { /* sem storage */ }
  await carregar()
}
defineExpose({ carregar, reabrir, pendentes })
</script>
