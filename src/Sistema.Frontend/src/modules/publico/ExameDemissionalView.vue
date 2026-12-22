<template>
  <v-app theme="ecoGranelLight">
    <v-main class="bg-grey-lighten-4">
      <div class="wrap">
        <div v-if="carregando" class="text-center pa-10"><v-progress-circular indeterminate color="green" /></div>
        <v-alert v-else-if="erro" type="error" variant="tonal" class="ma-4">{{ erro }}</v-alert>
        <template v-else-if="p">
          <div class="text-center my-4">
            <div class="text-h6 font-weight-bold">{{ p.empresa }}</div>
            <div class="text-body-2 text-medium-emphasis">Exame demissional</div>
          </div>
          <v-card rounded="lg">
            <v-card-text>
              <div class="text-subtitle-1 font-weight-bold mb-2">Olá, {{ p.primeiroNome }}!</div>
              <v-alert v-if="p.enviado" type="success" variant="tonal" density="compact" class="mb-3">
                Recebemos o seu exame do dia <b>{{ br(p.enviado.data) }}</b>. Obrigado!
              </v-alert>
              <template v-if="p.aberto">
                <p class="text-body-2 mb-3">
                  {{ p.enviado ? 'Se precisar corrigir, envie de novo: o novo arquivo substitui o anterior.'
                    : 'Envie a foto ou o PDF do ASO (o atestado que você recebeu no exame). Confira se a assinatura do médico e o resultado estão legíveis.' }}
                </p>
                <v-text-field v-model="data" type="date" :max="hoje()" label="Dia em que fez o exame" variant="outlined" density="compact" />
                <v-file-input v-model="arquivo" accept="image/*,.pdf" label="Foto ou PDF do exame" variant="outlined" density="compact"
                  prepend-icon="" prepend-inner-icon="mdi-paperclip" />
                <v-btn block color="green-darken-2" size="large" :loading="enviando" @click="enviar">Enviar exame</v-btn>
              </template>
              <p v-else-if="!p.enviado" class="text-body-2">{{ p.conferido ? 'O exame já foi conferido pela empresa.' : 'Este link venceu. Fale com a loja.' }}</p>
            </v-card-text>
          </v-card>
        </template>
      </div>
    </v-main>
  </v-app>
</template>

<script setup lang="ts">
import { ref, onMounted } from 'vue'
import { useRoute } from 'vue-router'
import api from '@/composables/useApi'
import { useNotifStore } from '@/stores/notif'

const token = String(useRoute().params.token ?? '')
const notif = useNotifStore()
const p = ref<any>(null)
const carregando = ref(true)
const erro = ref('')
const enviando = ref(false)
const arquivo = ref<any>(null)
const hoje = () => new Date(Date.now() - new Date().getTimezoneOffset() * 60000).toISOString().slice(0, 10)
const data = ref(hoje())
const br = (s: string) => s.split('-').reverse().join('/')

async function carregar() {
  try { p.value = (await api.get(`/exame-demissional/${token}`)).data }
  catch (e: any) { erro.value = e?.response?.data?.mensagem ?? 'Não foi possível abrir o link. Tente de novo.' }
  finally { carregando.value = false }
}
async function enviar() {
  const arq = Array.isArray(arquivo.value) ? arquivo.value[0] : arquivo.value
  if (!data.value) { notif.erro('Informe o dia em que fez o exame.'); return }
  if (!arq) { notif.erro('Escolha a foto ou o PDF do exame.'); return }
  enviando.value = true
  try {
    const fd = new FormData(); fd.append('data', data.value); fd.append('arquivo', arq)
    await api.post(`/exame-demissional/${token}`, fd)
    arquivo.value = null
    await carregar()
  } catch { /* o aviso do erro já aparece */ } finally { enviando.value = false }
}
onMounted(carregar)
</script>

<style scoped>
.wrap { max-width: 520px; margin: 0 auto; padding: 12px; }
</style>
