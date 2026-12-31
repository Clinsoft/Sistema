<template>
  <v-app theme="ecoGranelLight">
    <v-main class="bg-grey-lighten-4">
      <div class="wrap">
        <div v-if="carregando" class="text-center pa-10"><v-progress-circular indeterminate color="green" /></div>
        <v-alert v-else-if="erro" type="error" variant="tonal" class="ma-4">{{ erro }}</v-alert>

        <template v-else-if="p">
          <div class="text-center my-4">
            <div class="text-h6 font-weight-bold">{{ p.empresa }}</div>
            <div class="text-body-2 text-medium-emphasis">Processo de admissão</div>
          </div>

          <v-card class="mb-3" rounded="lg">
            <v-card-text>
              <div class="text-subtitle-1 font-weight-bold">Olá, {{ primeiroNome }}! 👋</div>
              <div class="text-body-2">Vaga: <b>{{ p.cargo }}</b> · {{ p.loja }}<br>Admissão prevista: <b>{{ br(p.dataAdmissao) }}</b></div>
              <div class="d-flex ga-1 mt-3 flex-wrap">
                <v-chip v-for="(e, i) in passos" :key="e.k" size="small" :color="corPasso(i)" :variant="i === passoAtual ? 'flat' : 'tonal'">
                  {{ i + 1 }}. {{ e.t }}
                </v-chip>
              </div>
            </v-card-text>
          </v-card>

          <v-alert v-if="p.motivo && p.aguardandoQuem === 'Candidato' && p.etapa !== 'Cancelado'" type="warning" variant="tonal" class="mb-3">
            <b>A empresa pediu uma correção:</b> {{ p.motivo }}
          </v-alert>

          <!-- Cancelado / Concluído -->
          <v-alert v-if="p.etapa === 'Cancelado'" type="error" variant="tonal">Este processo foi encerrado. Em caso de dúvida, fale com a loja.</v-alert>
          <v-alert v-else-if="p.etapa === 'Concluido'" type="success" variant="tonal">Sua admissão foi concluída. Seja muito bem-vinda! 💚</v-alert>

          <!-- 1. Dados + documentos -->
          <template v-else-if="p.etapa === 'DadosColaborador' && p.aguardandoQuem === 'Candidato'">
            <v-card class="mb-3" rounded="lg">
              <v-card-title class="text-subtitle-1 font-weight-bold">1. Seus dados</v-card-title>
              <v-card-text>
                <div class="sec">Pessoais</div>
                <v-text-field v-model="d.dataNascimento" label="Data de nascimento*" type="date" v-bind="f" />
                <v-select v-model="d.sexo" :items="['Feminino','Masculino']" label="Sexo*" v-bind="f" />
                <v-select v-model="d.estadoCivil" :items="['Solteira(o)','Casada(o)','União estável','Divorciada(o)','Viúva(o)']" label="Estado civil*" v-bind="f" />
                <v-select v-model="d.racaCor" :items="['Branca','Preta','Parda','Amarela','Indígena','Prefiro não informar']" label="Raça/cor* (exigido pelo eSocial)" v-bind="f" />
                <v-select v-model="d.escolaridade" :items="escolaridades" label="Escolaridade*" v-bind="f" />
                <v-text-field v-model="d.nomeMae" label="Nome da mãe*" v-bind="f" />
                <v-text-field v-model="d.nomePai" label="Nome do pai" v-bind="f" />
                <v-text-field v-model="d.naturalidade" label="Cidade/UF onde nasceu*" v-bind="f" />
                <v-text-field v-model="d.nacionalidade" label="Nacionalidade*" v-bind="f" />
                <v-text-field v-model="d.email" label="E-mail" type="email" v-bind="f" />

                <div class="sec">Documentos (números)</div>
                <v-text-field v-model="d.rg" label="RG*" v-bind="f" />
                <v-text-field v-model="d.rgOrgao" label="Órgão emissor / UF*" v-bind="f" />
                <v-text-field v-model="d.rgEmissao" label="Data de emissão do RG" type="date" v-bind="f" />
                <v-text-field v-model="d.pis" label="PIS/NIS (se tiver — está na CTPS digital ou no app Caixa)" v-bind="f" />
                <v-select v-model="d.primeiroEmprego" :items="['Não','Sim']" label="É o seu primeiro emprego registrado?*" v-bind="f" />
                <v-select v-model="d.ctpsTipo" :items="['Digital','Física (papel)']" label="Carteira de trabalho*" v-bind="f" />
                <div v-if="d.ctpsTipo === 'Física (papel)'" class="d-flex ga-2">
                  <v-text-field v-model="d.ctpsNumero" label="CTPS nº" v-bind="f" />
                  <v-text-field v-model="d.ctpsSerie" label="Série" v-bind="f" />
                  <v-text-field v-model="d.ctpsUf" label="UF" v-bind="f" style="max-width:80px" />
                </div>
                <div class="sec">Você tem estes documentos?</div>
                <div class="text-body-2 text-medium-emphasis mb-2">Não são obrigatórios. Se não tiver, marque "Não" e siga em frente.</div>
                <div v-for="q in perguntasTem" :key="q.k" class="d-flex align-center ga-2 mb-2">
                  <span class="text-body-2 flex-grow-1">{{ q.t }}</span>
                  <v-btn-toggle v-model="d[q.k]" density="compact" variant="outlined" color="green" divided>
                    <v-btn value="Sim" size="small">Sim</v-btn><v-btn value="Não" size="small">Não</v-btn>
                  </v-btn-toggle>
                </div>
                <v-text-field v-if="d.temTitulo === 'Sim'" v-model="d.titulo" label="Título de eleitor nº" v-bind="f" />
                <div v-if="d.temTitulo === 'Sim'" class="d-flex ga-2">
                  <v-text-field v-model="d.tituloZona" label="Zona" v-bind="f" />
                  <v-text-field v-model="d.tituloSecao" label="Seção" v-bind="f" />
                </div>
                <v-text-field v-if="d.temReservista === 'Sim' && d.sexo !== 'Feminino'" v-model="d.reservista" label="Certificado de reservista nº" v-bind="f" />
                <v-text-field v-if="d.temCnh === 'Sim'" v-model="d.cnh" label="CNH nº e categoria" v-bind="f" />
                <v-select v-model="d.deficiencia" :items="['Não','Física','Auditiva','Visual','Intelectual','Mental','Reabilitado(a)']" label="Possui deficiência?*" v-bind="f" />

                <div class="sec">Endereço</div>
                <v-text-field v-model="d.cep" label="CEP*" inputmode="numeric" v-bind="f" @blur="buscarCep" />
                <v-text-field v-model="d.logradouro" label="Rua*" v-bind="f" />
                <div class="d-flex ga-2"><v-text-field v-model="d.numero" label="Número*" v-bind="f" /><v-text-field v-model="d.complemento" label="Complemento" v-bind="f" /></div>
                <v-text-field v-model="d.bairro" label="Bairro*" v-bind="f" />
                <div class="d-flex ga-2"><v-text-field v-model="d.cidade" label="Cidade*" v-bind="f" /><v-text-field v-model="d.uf" label="UF*" maxlength="2" style="max-width:90px" v-bind="f" /></div>

                <div class="sec">Para receber o salário</div>
                <v-text-field v-model="d.pix" label="Chave Pix (no seu CPF, de preferência)" v-bind="f" />
                <div class="d-flex ga-2"><v-text-field v-model="d.banco" label="Banco" v-bind="f" /><v-text-field v-model="d.agencia" label="Agência" v-bind="f" /></div>
                <v-text-field v-model="d.conta" label="Conta (com dígito)" v-bind="f" />

                <div class="sec">Contato de emergência</div>
                <v-text-field v-model="d.emergenciaNome" label="Nome*" v-bind="f" />
                <v-text-field v-model="d.emergenciaFone" label="Telefone*" inputmode="tel" v-bind="f" />

                <div class="sec">Dependentes (filhos, cônjuge)</div>
                <div v-for="(dep, i) in d.dependentes" :key="i" class="dep mb-2">
                  <v-text-field v-model="dep.nome" label="Nome" v-bind="f" />
                  <div class="d-flex ga-2">
                    <v-text-field v-model="dep.cpf" label="CPF" v-bind="f" />
                    <v-text-field v-model="dep.nascimento" label="Nascimento" type="date" v-bind="f" />
                  </div>
                  <div class="d-flex align-center ga-2">
                    <v-select v-model="dep.parentesco" :items="['Filho(a)','Cônjuge','Outro']" label="Parentesco" v-bind="f" />
                    <v-btn icon="mdi-delete" variant="text" size="small" @click="d.dependentes.splice(i, 1)" />
                  </div>
                </div>
                <v-btn size="small" variant="tonal" prepend-icon="mdi-plus" @click="d.dependentes.push({ nome: '', cpf: '', nascimento: '', parentesco: 'Filho(a)' })">Adicionar dependente</v-btn>

                <div class="sec">Uniforme</div>
                <v-select v-model="d.uniforme" :items="['PP','P','M','G','GG','XG']" label="Tamanho da camiseta" v-bind="f" />
              </v-card-text>
            </v-card>

            <v-card class="mb-3" rounded="lg">
              <v-card-title class="text-subtitle-1 font-weight-bold">2. Fotos dos documentos</v-card-title>
              <v-card-text>
                <div class="text-body-2 mb-2">Tire uma foto nítida, com boa luz, de cada documento. O que você preencheu acima fica salvo.</div>
                <template v-for="g in gruposDoc" :key="g.t">
                <div class="sec">{{ g.t }}</div>
                <div v-for="t in g.itens" :key="t" class="docrow">
                  <div class="flex-grow-1">
                    <div class="text-body-2 font-weight-medium">{{ t }}<span v-if="p.obrigatorios.includes(t)" class="text-red">*</span></div>
                    <div v-for="x in docsDo(t)" :key="x.id" class="text-caption d-flex align-center">
                      <v-icon icon="mdi-check-circle" color="green" size="14" class="mr-1" />{{ x.nomeOriginal }}
                      <v-btn icon="mdi-close" size="x-small" variant="text" @click="apagarDoc(x.id)" />
                    </div>
                  </div>
                  <v-btn size="small" :color="docsDo(t).length ? 'grey' : 'green'" variant="tonal" :loading="enviando === t"
                    prepend-icon="mdi-camera" @click="escolher(t)">{{ docsDo(t).length ? 'Mais' : 'Enviar' }}</v-btn>
                </div>
                </template>
                <input ref="inputArq" type="file" accept="image/*,application/pdf" hidden @change="enviarArquivo">
              </v-card-text>
            </v-card>

            <v-alert v-if="pendencias.length" type="warning" variant="tonal" class="mb-3">
              <b>Falta só isto para enviar:</b>
              <ul class="pl-5"><li v-for="x in pendencias" :key="x">{{ x }}</li></ul>
              <div class="text-caption mt-1">O que você já preencheu está salvo.</div>
            </v-alert>
            <div v-if="salvoEm" class="text-caption text-medium-emphasis text-center mb-2">Salvo automaticamente às {{ salvoEm }}</div>
            <div class="d-flex ga-2 mb-8">
              <v-btn variant="tonal" :loading="salvando" @click="salvar(false)">Salvar rascunho</v-btn>
              <v-spacer />
              <v-btn color="green" variant="flat" :loading="salvando" @click="salvar(true)">Enviar para a empresa</v-btn>
            </div>
          </template>

          <!-- 3. Contrato e termos -->
          <template v-else-if="p.etapa === 'Termos'">
            <v-card class="mb-3" rounded="lg">
              <v-card-title class="text-subtitle-1 font-weight-bold">Contrato de trabalho e termos</v-card-title>
              <v-card-text>
                <div class="text-body-2 mb-2">Leia com atenção o seu contrato e os anexos. Ao aceitar, fica registrado data, hora e o aparelho usado — vale como a sua assinatura. Você poderá ver e guardar uma cópia depois.</div>
                <v-expansion-panels variant="accordion" class="mb-3">
                  <v-expansion-panel v-for="(doc, i) in p.documentosContrato" :key="i" :title="doc.titulo">
                    <v-expansion-panel-text><div class="contrato" v-html="doc.html" /></v-expansion-panel-text>
                  </v-expansion-panel>
                </v-expansion-panels>
                <div class="sec">Vale-transporte</div>
                <v-radio-group v-model="vt" hide-details>
                  <v-radio label="Não quero vale-transporte" value="Não" />
                  <v-radio label="Quero vale-transporte" value="Sim" />
                </v-radio-group>
                <v-text-field v-if="vt === 'Sim'" v-model="vtDet" label="Quais ônibus/linhas (ida e volta)?" v-bind="f" class="mt-2" />
                <v-checkbox v-model="li" color="green" hide-details class="mt-2"
                  label="Li o contrato e os anexos acima e concordo com eles." />
              </v-card-text>
              <v-card-actions>
                <v-spacer />
                <v-btn color="green" variant="flat" :disabled="!li || !vt || (vt === 'Sim' && !vtDet)" :loading="salvando" @click="aceitar">Aceitar contrato</v-btn>
              </v-card-actions>
            </v-card>
          </template>

          <!-- Aguardando empresa -->
          <v-alert v-else type="info" variant="tonal">
            <template v-if="p.etapa === 'ExameAdmissional'">
              <b>Exame admissional.</b>
              <span v-if="p.exameData"> Agendado para <b>{{ dataHora(p.exameData) }}</b><span v-if="p.exameLocal"> em <b>{{ p.exameLocal }}</b></span>. Leve um documento com foto.</span>
              <span v-else> A empresa vai agendar seu exame e te avisar.</span>
            </template>
            <template v-else>Recebemos suas informações! Agora é com a empresa — você será avisada sobre o próximo passo.</template>
          </v-alert>
          <v-card v-if="p.etapa === 'ExameAdmissional'" variant="outlined" class="mt-3 pa-3">
            <div class="font-weight-bold mb-1"><v-icon icon="mdi-stethoscope" color="green" /> Já fez o exame?</div>
            <div class="text-body-2 mb-2">Tire uma foto bem nítida do <b>ASO</b> (o atestado que a clínica entrega) ou envie o PDF.</div>
            <v-alert v-if="p.aso" type="success" variant="tonal" density="compact" class="mb-2">
              ASO enviado ({{ p.aso.nomeOriginal }}). A empresa vai conferir — se quiser, pode trocar o arquivo.
            </v-alert>
            <input ref="inputAso" type="file" accept="image/*,.pdf" hidden @change="enviarAso" />
            <v-btn color="green" variant="flat" block prepend-icon="mdi-camera" :loading="enviandoAso" @click="inputAso?.click()">
              {{ p.aso ? 'Trocar o ASO' : 'Enviar o ASO' }}
            </v-btn>
          </v-card>
          <div v-if="p.termosAceitosEm" class="text-center mt-3">
            <v-btn variant="tonal" color="green" prepend-icon="mdi-file-document-outline" :href="`/api/admissao-publica/${token}/contrato`" target="_blank">Ver meu contrato</v-btn>
          </div>
        </template>
      </div>
    </v-main>
  </v-app>
</template>

<script setup lang="ts">
import { ref, computed, onMounted, onBeforeUnmount, watch } from 'vue'
import { useRoute } from 'vue-router'
import api from '@/composables/useApi'
import { useNotifStore } from '@/stores/notif'

const route = useRoute()
const notif = useNotifStore()
const token = String(route.params.token ?? '')
const p = ref<any>(null)
const carregando = ref(true)
const erro = ref('')
const salvando = ref(false)
const enviando = ref('')
const inputArq = ref<HTMLInputElement | null>(null)
let tipoSel = ''
const vt = ref(''); const vtDet = ref(''); const li = ref(false)
const f = { density: 'compact', variant: 'outlined', hideDetails: true, class: 'mb-2' } as const
const escolaridades = ['Fundamental incompleto', 'Fundamental completo', 'Médio incompleto', 'Médio completo', 'Superior incompleto', 'Superior completo']

const vazio = () => ({ dataNascimento: '', sexo: '', estadoCivil: '', racaCor: '', escolaridade: '', nomeMae: '', nomePai: '',
  naturalidade: '', nacionalidade: 'Brasileira', email: '', rg: '', rgOrgao: '', rgEmissao: '', pis: '', primeiroEmprego: '', ctpsTipo: 'Digital', ctpsNumero: '', ctpsSerie: '', ctpsUf: '',
  titulo: '', tituloZona: '', tituloSecao: '', reservista: '', cnh: '', temTitulo: '', temReservista: '', temCnh: '', temCertidao: '', deficiencia: 'Não', cep: '', logradouro: '', numero: '', complemento: '',
  bairro: '', cidade: '', uf: '', pix: '', banco: '', agencia: '', conta: '', emergenciaNome: '', emergenciaFone: '',
  dependentes: [] as any[], uniforme: '' })
const d = ref<any>(vazio())

const passos = [{ k: 'DadosColaborador', t: 'Dados' }, { k: 'ExameAdmissional', t: 'Exame' }, { k: 'Termos', t: 'Termos' }, { k: 'Aprovacao', t: 'Aprovação' }]
const passoAtual = computed(() => p.value?.etapa === 'Concluido' ? 4 : passos.findIndex(x => x.k === p.value?.etapa))
const corPasso = (i: number) => i < passoAtual.value ? 'green' : i === passoAtual.value ? 'green-darken-2' : 'grey'
const primeiroNome = computed(() => (p.value?.nome ?? '').split(' ')[0])
const br = (s: string) => s ? new Date(s.slice(0, 10) + 'T12:00').toLocaleDateString('pt-BR') : ''
const dataHora = (s: string) => new Date(s).toLocaleString('pt-BR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' })
const docsDo = (t: string) => (p.value?.documentos ?? []).filter((x: any) => x.tipo === t)

// Documentos que a pessoa pode não ter: pergunta em vez de exigir
const perguntasTem = computed(() => [
  { k: 'temTitulo', t: 'Título de eleitor' },
  ...(d.value.sexo === 'Feminino' ? [] : [{ k: 'temReservista', t: 'Certificado de reservista' }]),
  { k: 'temCnh', t: 'Carteira de motorista (CNH)' },
  { k: 'temCertidao', t: 'Certidão de nascimento ou casamento' },
])
const docPergunta: Record<string, string> = { 'Título de eleitor': 'temTitulo', 'Certificado de reservista': 'temReservista', 'Certidão de nascimento ou casamento': 'temCertidao' }
const gruposDoc = computed(() => {
  const tipos: string[] = p.value?.tiposDocumento ?? [], ob: string[] = p.value?.obrigatorios ?? []
  const some = (t: string) => !docsDo(t).length && (d.value[docPergunta[t]] === 'Não' || (t === 'Certificado de reservista' && d.value.sexo === 'Feminino'))
  return [{ t: 'Obrigatórios', itens: tipos.filter(t => ob.includes(t)) },
    { t: 'Só se você tiver', itens: tipos.filter(t => !ob.includes(t) && !some(t)) }]
})
const tentouEnviar = ref(false)
const pendencias = computed(() => !tentouEnviar.value ? [] : [
  ...obrigCampos.filter(([k]) => !String(d.value[k] ?? '').trim()).map(([, n]) => n[0].toUpperCase() + n.slice(1)),
  ...(p.value?.obrigatorios ?? []).filter((t: string) => !docsDo(t).length).map((t: string) => `Foto: ${t}`)])

// Rascunho automático: nada do que foi digitado se perde ao enviar foto, abrir a câmera ou fechar a página
const salvoEm = ref('')
let ultimoJson = ''
let timer: ReturnType<typeof setTimeout> | undefined
const podeEditar = () => p.value?.etapa === 'DadosColaborador' && p.value?.aguardandoQuem === 'Candidato'
async function salvarRascunho() {
  clearTimeout(timer)
  const json = JSON.stringify(d.value)
  if (!podeEditar() || salvando.value || json === ultimoJson) return
  try {
    await api.put(`/admissao-publica/${token}/dados`, { json, enviar: false }, { _quiet: true })
    ultimoJson = json
    salvoEm.value = new Date().toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })
  } catch { /* sem internet: tenta de novo na próxima alteração */ }
}
watch(d, () => { if (podeEditar()) { clearTimeout(timer); timer = setTimeout(salvarRascunho, 1500) } }, { deep: true })
const aoEsconder = () => { if (document.visibilityState === 'hidden') salvarRascunho() }
document.addEventListener('visibilitychange', aoEsconder)
onBeforeUnmount(() => { document.removeEventListener('visibilitychange', aoEsconder); clearTimeout(timer) })

/** soDocs = atualiza só a lista de documentos, sem mexer no que está digitado no formulário. */
async function carregar(soDocs = false) {
  try {
    const r = await api.get(`/admissao-publica/${token}`)
    p.value = r.data
    if (soDocs) return
    if (r.data.dadosJson) { try { d.value = { ...vazio(), ...JSON.parse(r.data.dadosJson) } } catch { /* ignora */ } }
    if (!d.value.email && r.data.email) d.value.email = r.data.email
    for (const [t, k] of Object.entries(docPergunta)) if (!d.value[k] && docsDo(t).length) d.value[k] = 'Sim'
    ultimoJson = JSON.stringify(d.value)
  } catch (e: any) {
    erro.value = e?.response?.data?.mensagem ?? 'Link inválido ou expirado.'
  } finally { carregando.value = false }
}

async function buscarCep() {
  const cep = (d.value.cep ?? '').replace(/\D/g, '')
  if (cep.length !== 8 || d.value.logradouro) return
  try {
    const r = await fetch(`https://viacep.com.br/ws/${cep}/json/`).then(x => x.json())
    if (!r.erro) Object.assign(d.value, { logradouro: r.logradouro, bairro: r.bairro, cidade: r.localidade, uf: r.uf })
  } catch { /* sem internet: digita */ }
}

function escolher(t: string) { salvarRascunho(); tipoSel = t; inputArq.value?.click() }
async function enviarArquivo(ev: Event) {
  const el = ev.target as HTMLInputElement
  const arq = el.files?.[0]; el.value = ''
  if (!arq) return
  enviando.value = tipoSel
  try {
    const fd = new FormData(); fd.append('tipo', tipoSel); fd.append('arquivo', arq)
    await api.post(`/admissao-publica/${token}/documentos`, fd, { timeout: 120000 })
    await carregar(true)
  } catch { /* erro já avisado */ } finally { enviando.value = '' }
}
const inputAso = ref<HTMLInputElement | null>(null)
const enviandoAso = ref(false)
async function enviarAso(ev: Event) {
  const el = ev.target as HTMLInputElement
  const arq = el.files?.[0]; el.value = ''
  if (!arq) return
  enviandoAso.value = true
  try {
    const fd = new FormData(); fd.append('arquivo', arq)
    await api.post(`/admissao-publica/${token}/aso`, fd, { timeout: 120000 })
    await carregar()
  } catch { /* erro já avisado */ } finally { enviandoAso.value = false }
}
async function apagarDoc(id: string) {
  await api.delete(`/admissao-publica/${token}/documentos/${id}`); await carregar(true)
}

const obrigCampos: [string, string][] = [['dataNascimento', 'data de nascimento'], ['sexo', 'sexo'], ['estadoCivil', 'estado civil'],
  ['racaCor', 'raça/cor'], ['escolaridade', 'escolaridade'], ['nomeMae', 'nome da mãe'], ['naturalidade', 'naturalidade'], ['nacionalidade', 'nacionalidade'], ['rg', 'RG'], ['rgOrgao', 'órgão emissor do RG'], ['primeiroEmprego', 'primeiro emprego'], ['ctpsTipo', 'carteira de trabalho'], ['deficiencia', 'deficiência'],
  ['cep', 'CEP'], ['logradouro', 'rua'], ['numero', 'número'], ['bairro', 'bairro'], ['cidade', 'cidade'], ['uf', 'UF'],
  ['emergenciaNome', 'contato de emergência'], ['emergenciaFone', 'telefone de emergência']]

async function salvar(enviar: boolean) {
  if (enviar) {
    tentouEnviar.value = true
    if (pendencias.value.length) { await salvarRascunho(); notif.erro('Ainda não foi enviado. Veja o que falta na lista acima do botão.'); return }
    // marcou "Não tenho": não manda número digitado antes por engano
    if (d.value.temTitulo === 'Não') Object.assign(d.value, { titulo: '', tituloZona: '', tituloSecao: '' })
    if (d.value.temReservista === 'Não') d.value.reservista = ''
    if (d.value.temCnh === 'Não') d.value.cnh = ''
  }
  clearTimeout(timer)
  salvando.value = true
  try {
    await api.put(`/admissao-publica/${token}/dados`, { json: JSON.stringify(d.value), enviar })
    notif.ok(enviar ? 'Enviado! A empresa vai conferir.' : 'Rascunho salvo.')
    if (enviar) await carregar()
  } catch { /* avisado */ } finally { salvando.value = false }
}

async function aceitar() {
  salvando.value = true
  try {
    await api.post(`/admissao-publica/${token}/termos`, { hash: p.value.termosHash, valeTransporte: vt.value === 'Sim' ? `Sim — ${vtDet.value}` : 'Não' })
    notif.ok('Termos aceitos!'); await carregar()
  } catch { /* avisado */ } finally { salvando.value = false }
}

onMounted(() => carregar())
</script>

<style scoped>
.wrap { max-width: 560px; margin: 0 auto; padding: 8px 12px 24px; }
.sec { font-size: 12px; font-weight: 700; text-transform: uppercase; letter-spacing: .04em; color: #2e7d32; margin: 14px 0 6px; }
.docrow { display: flex; align-items: center; gap: 8px; padding: 8px 0; border-bottom: 1px solid rgba(0,0,0,.08); }
.dep { border: 1px dashed rgba(0,0,0,.2); border-radius: 8px; padding: 8px; }
.contrato { font-family: Georgia, serif; font-size: 13px; line-height: 1.5; }
.contrato :deep(h2) { font-size: 15px; text-align: center; margin: 6px 0; }
.contrato :deep(h3) { font-size: 13px; margin: 12px 0 4px; }
.contrato :deep(p) { margin: 4px 0; text-align: justify; }
.contrato :deep(.empresa), .contrato :deep(.sub) { text-align: center; }
.contrato :deep(.falta) { background: #fff3cd; }
</style>
