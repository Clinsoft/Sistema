<template>
  <v-alert :type="falta.length ? 'warning' : 'info'" variant="tonal" density="compact" class="mb-3 text-body-2">
    <b>Pedido de exame {{ tipo.toLowerCase() }}</b> — Segurança do Trabalho (Araçatuba)
    <div v-if="falta.length">Falta preencher: <b>{{ falta.join(', ') }}</b>.</div>
    <template v-else>
      <pre class="msg">{{ msg }}</pre>
      <div class="d-flex flex-wrap ga-2">
        <v-btn size="small" color="teal" variant="flat" prepend-icon="mdi-whatsapp" @click="abrirZap">Enviar para a Segurança do Trabalho</v-btn>
        <v-btn size="small" variant="outlined" prepend-icon="mdi-content-copy" @click="copiar">Copiar mensagem</v-btn>
      </div>
      <div class="text-caption mt-1">O WhatsApp abre com o texto pronto: escolha o contato da Segurança do Trabalho e envie.</div>
    </template>
  </v-alert>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { useNotifStore } from '@/stores/notif'
import { faltaNoExame, mensagemExame, type PessoaExame } from './mensagemExame'

const props = defineProps<{ pessoa: PessoaExame; tipo: 'Admissional' | 'Demissional' }>()
const notif = useNotifStore()
const falta = computed(() => faltaNoExame(props.pessoa))
const msg = computed(() => mensagemExame(props.pessoa, props.tipo))
const abrirZap = () => window.open(`https://wa.me/?text=${encodeURIComponent(msg.value)}`, '_blank')
async function copiar() {
  try { await navigator.clipboard.writeText(msg.value); notif.ok('Mensagem copiada.') } catch { prompt('Copie a mensagem:', msg.value) }
}
</script>

<style scoped>
.msg { white-space: pre-wrap; font-family: inherit; margin: 8px 0; padding: 8px 10px; border-radius: 6px; background: rgba(128,128,128,.12); }
</style>
