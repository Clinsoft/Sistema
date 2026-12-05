<template>
  <v-dialog v-model="aberto" max-width="440">
    <v-card>
      <v-card-title class="d-flex align-center ga-2">
        <v-icon icon="mdi-basket-fill" color="teal" /> Semana de abastecimento
      </v-card-title>
      <v-card-text>
        Esta semana ({{ periodo }}) <b>é a sua vez do abastecimento e reposição</b> da loja. As colegas do turno ajudam — é trabalho de equipe.
        Siga o checklist todos os dias e marque o que for feito.
      </v-card-text>
      <v-card-actions>
        <v-btn variant="text" @click="fechar">Entendi</v-btn>
        <v-spacer />
        <v-btn color="teal" variant="flat" prepend-icon="mdi-format-list-checks" @click="abrirChecklist">Abrir checklist</v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>

<script setup lang="ts">
import { ref, onMounted } from 'vue'
import { useRouter } from 'vue-router'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'

// Lembrete: a partir de segunda, no 1º acesso da semana, avisa a responsável pelo abastecimento.
// (Se ela folgar na segunda, aparece no primeiro dia em que entrar.)
const auth = useAuthStore()
const router = useRouter()
const aberto = ref(false)
const periodo = ref('')
const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
const br = (d: Date) => `${String(d.getDate()).padStart(2, '0')}/${String(d.getMonth() + 1).padStart(2, '0')}`
let chave = ''

onMounted(async () => {
  const hoje = new Date()
  if (hoje.getDay() === 0 || !auth.empresaId) return            // domingo não avisa
  const dom = new Date(hoje); dom.setDate(hoje.getDate() - hoje.getDay())
  const sab = new Date(dom); sab.setDate(dom.getDate() + 6)
  chave = `lembreteAbast-${auth.usuario?.id}-${iso(dom)}`
  try { if (localStorage.getItem(chave)) return } catch { /* sem storage */ }
  try {
    const r = await api.get('/escala/minha', { params: { empresaId: auth.empresaId, inicio: iso(hoje), fim: iso(hoje) } })
    if ((r.data?.tarefas ?? []).some((t: any) => t.inicioSemana === iso(dom))) {
      periodo.value = `${br(dom)} a ${br(sab)}`
      aberto.value = true
    }
  } catch { /* silencioso */ }
})

function fechar() {
  aberto.value = false
  try { localStorage.setItem(chave, '1') } catch { /* sem storage */ }
}
function abrirChecklist() { fechar(); router.push('/equipe/escala') }
</script>
