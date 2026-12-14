<template>
  <div class="pa-4 d-flex justify-center">
    <div style="width: 100%; max-width: 760px">
      <div class="text-center mb-4">
        <div class="text-h3 font-weight-bold">{{ relogio }}</div>
        <div class="text-body-1 text-medium-emphasis">{{ dataExtenso }}</div>
        <div v-if="info?.autorizado" class="text-caption text-medium-emphasis">Ponto · {{ info.loja }} · {{ info.terminal }}</div>
      </div>

      <v-alert v-if="info && !info.autorizado" type="warning" variant="tonal">
        Este computador <b>não está autorizado</b> para registrar ponto. O gestor autoriza em <b>RH → Ponto → Terminais</b>, abrindo essa tela neste computador.
      </v-alert>

      <!-- 1. escolher nome -->
      <v-card v-if="info?.autorizado && !sel" variant="outlined" class="pa-4">
        <div class="text-h6 mb-3">Quem é você?</div>
        <div class="d-flex flex-wrap ga-3">
          <v-btn v-for="c in info.colaboradoras" :key="c.id" size="x-large" variant="tonal" color="primary" :disabled="!c.temPin"
            style="min-width: 220px" @click="escolher(c)">
            {{ c.nome.split(' ')[0] }} {{ c.nome.split(' ').slice(-1)[0] }}
          </v-btn>
        </div>
        <div v-if="info.colaboradoras.some((c: any) => !c.temPin)" class="text-caption text-medium-emphasis mt-3">
          Nome apagado = PIN ainda não cadastrado (peça ao gestor).
        </div>
      </v-card>

      <!-- 2. PIN -->
      <v-card v-if="sel && !sit" variant="outlined" class="pa-4 text-center">
        <div class="text-h6 mb-2">Olá, {{ sel.nome.split(' ')[0] }}! Digite seu PIN</div>
        <v-otp-input v-model="pin" :length="pinLen" type="password" class="mb-2" @finish="identificar" />
        <div class="d-flex justify-center ga-2">
          <v-btn variant="text" @click="pinLen = pinLen === 4 ? 6 : 4">PIN de {{ pinLen === 4 ? 6 : 4 }} números</v-btn>
          <v-btn variant="text" @click="sair">Voltar</v-btn>
          <v-btn color="primary" variant="flat" :loading="carregando" :disabled="pin.length < 4" @click="identificar">Continuar</v-btn>
        </div>
      </v-card>

      <!-- 3. marcar -->
      <template v-if="sit">
        <v-card variant="outlined" class="pa-4 mb-3">
          <div class="d-flex flex-wrap ga-4">
            <div style="position: relative; width: 320px; height: 240px; background: #111; border-radius: 12px; overflow: hidden">
              <video ref="video" autoplay playsinline muted style="width: 100%; height: 100%; object-fit: cover; transform: scaleX(-1)" />
              <div v-if="erroCamera" class="text-white text-caption pa-3" style="position: absolute; inset: 0">{{ erroCamera }}</div>
            </div>
            <div class="flex-grow-1">
              <div class="text-h6">{{ sit.nome }}</div>
              <div class="text-body-2 text-medium-emphasis mb-2">Escala de hoje: <b>{{ sit.escala ?? 'sem escala' }}</b></div>
              <div v-for="m in sit.marcacoes" :key="m.codigo" class="text-body-2">✔ {{ m.rotulo }} — <b>{{ m.hora }}</b> <span class="text-caption text-medium-emphasis">({{ m.codigo }})</span></div>
              <v-btn class="mt-4" size="x-large" color="success" block :loading="marcando" :disabled="!!erroCamera" prepend-icon="mdi-camera" @click="marcar">
                Registrar {{ sit.proxima }}
              </v-btn>
            </div>
          </div>
          <canvas ref="canvas" width="480" height="360" style="display: none" />
        </v-card>

        <v-alert v-if="comprovante" type="success" variant="tonal" class="mb-3" prominent>
          <div class="text-h6">Ponto registrado às {{ comprovante.hora }}</div>
          {{ comprovante.data }} · Comprovante <b>{{ comprovante.codigo }}</b> — anote ou tire foto se quiser guardar.
        </v-alert>

        <!-- ajustes para ela aprovar -->
        <v-card v-for="a in sit.ajustes" :key="a.id" variant="tonal" color="warning" class="pa-3 mb-2">
          <div class="text-body-2">
            <b>{{ a.solicitanteNome || 'Gestor' }}</b> pediu para
            <b>{{ a.tipo === 'Incluir' ? `incluir marcação às ${a.hora}` : `desconsiderar a marcação das ${a.hora}` }}</b>
            no dia <b>{{ fmtD(a.data) }}</b>. Motivo: {{ a.justificativa }}
          </div>
          <div class="d-flex ga-2 mt-2">
            <v-btn color="success" variant="flat" size="small" @click="responderAjuste(a, true)">Está certo, concordo</v-btn>
            <v-btn color="error" variant="tonal" size="small" @click="responderAjuste(a, false)">Não concordo</v-btn>
          </div>
        </v-card>

        <!-- espelho do mês anterior -->
        <v-card v-if="sit.espelhoPendente" variant="outlined" class="pa-3 mb-2">
          <div class="d-flex align-center">
            <div class="text-body-1">Confira seu <b>espelho de ponto de {{ String(sit.espelhoPendente.mes).padStart(2, '0') }}/{{ sit.espelhoPendente.ano }}</b>.</div>
            <v-spacer />
            <v-btn color="primary" variant="flat" @click="abrirEspelho">Conferir</v-btn>
          </div>
        </v-card>

        <div class="d-flex ga-2">
          <v-btn variant="text" prepend-icon="mdi-clock-plus-outline" @click="dlgEsqueci = true">Esqueci de marcar</v-btn>
          <v-spacer />
          <v-btn variant="tonal" @click="sair">Sair</v-btn>
        </div>
      </template>
    </div>

    <!-- esqueci -->
    <v-dialog v-model="dlgEsqueci" max-width="420">
      <v-card>
        <v-card-title>Pedir inclusão de marcação</v-card-title>
        <v-card-text>
          <v-row dense>
            <v-col cols="7"><v-text-field v-model="esq.data" type="date" label="Dia" density="compact" /></v-col>
            <v-col cols="5"><v-text-field v-model="esq.hora" type="time" label="Hora" density="compact" /></v-col>
          </v-row>
          <v-text-field v-model="esq.justificativa" label="O que aconteceu?" density="compact" />
          <div class="text-caption text-medium-emphasis">O gestor precisa aprovar. A marcação original nunca é apagada.</div>
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="dlgEsqueci = false">Cancelar</v-btn>
          <v-btn color="primary" variant="flat" @click="pedirAjuste">Enviar</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- espelho -->
    <v-dialog v-model="dlgEspelho" max-width="760" scrollable>
      <v-card v-if="espelho">
        <v-card-title>Espelho de ponto {{ String(espelho.mes).padStart(2, '0') }}/{{ espelho.ano }}</v-card-title>
        <v-card-text>
          <v-table density="compact">
            <thead><tr><th>Dia</th><th>Escala</th><th>Marcações</th><th class="text-right">Trabalhado</th><th>Obs.</th></tr></thead>
            <tbody>
              <tr v-for="d in espelho.dias" :key="d.data">
                <td>{{ fmtD(d.data) }} {{ d.diaSemana }}</td><td>{{ d.escala ?? '—' }}</td><td>{{ d.marcacoes.join('  ') }}</td>
                <td class="text-right">{{ hm(d.trabalhado) }}</td><td class="text-caption">{{ d.obs.join(', ') }}</td>
              </tr>
            </tbody>
            <tfoot><tr class="font-weight-bold"><td colspan="3">Total (previsto {{ hm(espelho.totalPrevisto) }})</td><td class="text-right">{{ hm(espelho.totalTrabalhado) }}</td><td /></tr></tfoot>
          </v-table>
          <div class="text-caption text-medium-emphasis">(*) = marcação incluída por ajuste aprovado.</div>
          <v-textarea v-model="comentarioEsp" label="Se algo estiver errado, explique aqui" rows="2" density="compact" class="mt-2" />
        </v-card-text>
        <v-card-actions>
          <v-btn variant="text" @click="dlgEspelho = false">Depois</v-btn>
          <v-spacer />
          <v-btn color="error" variant="tonal" :disabled="!comentarioEsp.trim()" @click="conferir(false)">Não concordo</v-btn>
          <v-btn color="success" variant="flat" @click="conferir(true)">Conferi e concordo</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted, onBeforeUnmount, nextTick } from 'vue'
import api from '@/composables/useApi'
import { useNotifStore } from '@/stores/notif'

const notif = useNotifStore()
const token = localStorage.getItem('pontoTerminal') ?? ''
const hdr = { headers: { 'X-Ponto-Terminal': token } }
const info = ref<any>(null)
const sel = ref<any>(null)
const pin = ref('')
const pinLen = ref(4)
const sit = ref<any>(null)
const carregando = ref(false)
const marcando = ref(false)
const comprovante = ref<any>(null)
const erroCamera = ref('')
const video = ref<HTMLVideoElement | null>(null)
const canvas = ref<HTMLCanvasElement | null>(null)
let stream: MediaStream | null = null
let inatividade: any = null
const agora = ref(new Date())
let tick: any = null
const relogio = computed(() => agora.value.toLocaleTimeString('pt-BR'))
const dataExtenso = computed(() => agora.value.toLocaleDateString('pt-BR', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' }))
const fmtD = (s: string) => s ? s.slice(0, 10).split('-').reverse().join('/') : ''
const hm = (m: number) => `${Math.floor(m / 60)}h${String(m % 60).padStart(2, '0')}`
const erroMsg = (e: any, p: string) => notif.erro(e?.response?.data?.mensagem ?? p)

async function carregar() {
  try { info.value = (await api.get('/ponto/kiosk', hdr)).data } catch { info.value = { autorizado: false } }
}
function reiniciarInatividade() { clearTimeout(inatividade); inatividade = setTimeout(sair, 90_000) }
function escolher(c: any) { sel.value = c; pin.value = ''; reiniciarInatividade() }
async function identificar() {
  if (pin.value.length < 4) return
  carregando.value = true
  try {
    sit.value = (await api.post('/ponto/kiosk/identificar', { usuarioId: sel.value.id, pin: pin.value }, hdr)).data
    comprovante.value = null
    await nextTick(); ligarCamera(); reiniciarInatividade()
  } catch (e) { erroMsg(e, 'Erro ao identificar.'); pin.value = '' }
  finally { carregando.value = false }
}
async function ligarCamera() {
  erroCamera.value = ''
  try {
    stream = await navigator.mediaDevices.getUserMedia({ video: { width: 640, height: 480, facingMode: 'user' }, audio: false })
    if (video.value) video.value.srcObject = stream
  } catch { erroCamera.value = 'Câmera não disponível. Conecte/libere a webcam (o ponto exige foto).' }
}
function desligarCamera() { stream?.getTracks().forEach(t => t.stop()); stream = null }
function capturar(): string | null {
  const v = video.value, c = canvas.value
  if (!v || !c || !v.videoWidth) return null
  const ctx = c.getContext('2d')!
  ctx.drawImage(v, 0, 0, c.width, c.height)
  return c.toDataURL('image/jpeg', 0.8)
}
async function marcar() {
  const foto = capturar()
  if (!foto) { notif.erro('Câmera ainda não pronta. Aguarde a imagem aparecer.'); return }
  marcando.value = true
  try {
    const r = (await api.post('/ponto/kiosk/marcar', { usuarioId: sel.value.id, pin: pin.value, foto }, hdr)).data
    comprovante.value = r; sit.value = r.situacao
    clearTimeout(inatividade); inatividade = setTimeout(sair, 12_000)
  } catch (e) { erroMsg(e, 'Erro ao registrar.') }
  finally { marcando.value = false }
}
async function responderAjuste(a: any, aprovar: boolean) {
  try { sit.value = (await api.post(`/ponto/kiosk/ajustes/${a.id}/responder`, { usuarioId: sel.value.id, pin: pin.value, aprovar }, hdr)).data; reiniciarInatividade() }
  catch (e) { erroMsg(e, 'Erro.') }
}
const dlgEsqueci = ref(false)
const esq = ref({ data: new Date().toISOString().slice(0, 10), hora: '', justificativa: '' })
async function pedirAjuste() {
  try {
    sit.value = (await api.post('/ponto/kiosk/ajustes', { usuarioId: sel.value.id, pin: pin.value, ...esq.value }, hdr)).data
    dlgEsqueci.value = false; notif.ok('Pedido enviado ao gestor.'); reiniciarInatividade()
  } catch (e) { erroMsg(e, 'Erro ao enviar.') }
}
const dlgEspelho = ref(false)
const espelho = ref<any>(null)
const comentarioEsp = ref('')
async function abrirEspelho() {
  const p = sit.value.espelhoPendente
  try {
    espelho.value = (await api.post('/ponto/kiosk/espelho', { usuarioId: sel.value.id, pin: pin.value, ano: p.ano, mes: p.mes }, hdr)).data
    comentarioEsp.value = ''; dlgEspelho.value = true; clearTimeout(inatividade)
  } catch (e) { erroMsg(e, 'Erro ao abrir o espelho.') }
}
async function conferir(concordou: boolean) {
  try {
    const r = (await api.post('/ponto/kiosk/espelho', { usuarioId: sel.value.id, pin: pin.value, ano: espelho.value.ano, mes: espelho.value.mes,
      concordou, comentario: comentarioEsp.value }, hdr)).data
    sit.value = r.situacao; dlgEspelho.value = false
    notif.ok(concordou ? 'Espelho conferido.' : 'Registrado. O gestor vai conversar com você.'); reiniciarInatividade()
  } catch (e) { erroMsg(e, 'Erro.') }
}
function sair() {
  clearTimeout(inatividade); desligarCamera()
  sel.value = null; sit.value = null; pin.value = ''; comprovante.value = null; dlgEsqueci.value = false; dlgEspelho.value = false
  carregar()
}
onMounted(() => { carregar(); tick = setInterval(() => (agora.value = new Date()), 1000) })
onBeforeUnmount(() => { clearInterval(tick); clearTimeout(inatividade); desligarCamera() })
</script>
