<template>
  <v-main class="bg-background">
    <v-container class="fill-height" fluid>
      <v-row align="center" justify="center">
        <v-col cols="12" sm="8" md="5" lg="4">
          <v-card rounded="xl" elevation="4" class="pa-6">
            <div class="text-center mb-4">
              <img src="/logo-ecogranel.png" alt="EcoGranel" style="height:64px;object-fit:contain" />
              <div class="text-h6 font-weight-bold mt-2">Olá, {{ nome }}! Crie sua senha</div>
              <div class="text-body-2 text-medium-emphasis mt-1">
                A senha do CPF vale só para o primeiro acesso. Escolha uma que só você saiba: ela confirma seus holerites e comunicados.
              </div>
            </div>
            <v-form ref="form" @submit.prevent="salvar">
              <v-text-field v-model="nova" label="Nova senha" :type="ver ? 'text' : 'password'" autocomplete="new-password"
                prepend-inner-icon="mdi-lock-outline" :append-inner-icon="ver ? 'mdi-eye-off' : 'mdi-eye'"
                @click:append-inner="ver = !ver" variant="outlined" density="comfortable" autofocus
                hint="Pelo menos 6 caracteres. Não use números do seu CPF." persistent-hint
                :rules="[v => (v ?? '').length >= 6 || 'Use pelo menos 6 caracteres']" class="mb-3" />
              <v-text-field v-model="repete" label="Repita a nova senha" :type="ver ? 'text' : 'password'" autocomplete="new-password"
                prepend-inner-icon="mdi-lock-check-outline" variant="outlined" density="comfortable"
                :rules="[v => v === nova || 'As senhas não são iguais']" class="mb-3" />
              <v-btn type="submit" color="primary" block size="large" rounded="lg" :loading="salvando">Salvar e entrar</v-btn>
            </v-form>
            <div class="text-center mt-4"><v-btn variant="text" size="small" @click="auth.sair()">Sair</v-btn></div>
          </v-card>
        </v-col>
      </v-row>
    </v-container>
  </v-main>
</template>

<script setup lang="ts">
import { ref, computed } from 'vue'
import { useRouter } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'

const auth = useAuthStore()
const notif = useNotifStore()
const router = useRouter()
const nome = computed(() => (auth.usuario?.nome ?? '').split(' ')[0])
const form = ref()
const nova = ref('')
const repete = ref('')
const ver = ref(false)
const salvando = ref(false)

async function salvar() {
  const { valid } = await form.value.validate()
  if (!valid) return
  salvando.value = true
  try {
    await auth.trocarSenhaInicial(nova.value)
    notif.ok('Senha criada! Use ela nos próximos acessos.')
    router.push(auth.usuario?.role === 'Atendente' ? '/desempenho/meu' : '/')
  } catch { /* o aviso de erro já aparece */ } finally { salvando.value = false }
}
</script>
