<template>
  <div class="pa-4">
    <div class="d-flex align-center mb-3 flex-wrap ga-2">
      <div>
        <div class="text-h6 font-weight-bold">Processo de admissão</div>
        <div class="text-caption text-medium-emphasis">Fluxo padrão · a candidata preenche os dados, envia documentos e aceita os termos pelo link</div>
      </div>
      <v-spacer />
      <v-text-field v-model="busca" placeholder="Buscar por nome" prepend-inner-icon="mdi-magnify" density="compact"
        hide-details variant="outlined" style="max-width:260px" />
      <v-btn color="green" variant="flat" prepend-icon="mdi-account-plus" @click="abrirNova">Nova admissão</v-btn>
    </div>

    <div class="quadro">
      <div v-for="c in colunas" :key="c.k" class="coluna">
        <div class="col-tit" :class="c.cls">{{ c.t }} ({{ doCol(c.k).length }})</div>
        <v-card v-for="x in doCol(c.k)" :key="x.id" class="mb-2 cartao" rounded="lg" variant="outlined" @click="abrir(x.id)">
          <v-card-text class="pa-3">
            <div class="font-weight-bold text-truncate">{{ x.nome }}</div>
            <div class="text-caption">{{ fone(x.celular) }} · {{ x.loja }}</div>
            <v-chip size="x-small" class="my-1" :color="status(x).cor" variant="tonal">{{ status(x).t }}</v-chip>
            <div class="d-flex text-caption mt-1">
              <div><div class="text-medium-emphasis">{{ c.k === 'Cancelado' ? 'Iniciado em' : 'Admissão em' }}</div>{{ br(c.k === 'Cancelado' ? x.criadoEm : x.dataAdmissao) }}</div>
              <v-spacer />
              <div class="text-right"><div class="text-medium-emphasis">{{ x.finalizadoEm ? 'Finalizado em' : 'Atualizado' }}</div>{{ x.finalizadoEm ? br(x.finalizadoEm) : ha(x.atualizadoEm) }}</div>
            </div>
            <div class="text-caption text-medium-emphasis mt-1">Processo #{{ x.codigo }}</div>
          </v-card-text>
        </v-card>
      </div>
    </div>

    <!-- Nova / editar admissão -->
    <v-dialog v-model="dlgNova" max-width="560">
      <v-card>
        <v-card-title>{{ form.id ? 'Editar admissão' : 'Nova admissão' }}</v-card-title>
        <v-card-text>
          <div class="sec">Dados do candidato</div>
          <v-text-field v-model="form.cpf" label="CPF*" v-bind="fd" />
          <v-text-field v-model="form.nome" label="Nome completo*" v-bind="fd" />
          <div class="d-flex ga-2">
            <v-text-field v-model="form.rg" label="RG" maxlength="20" v-bind="fd" />
            <v-text-field v-model="form.dataNascimento" label="Data de nascimento" type="date" v-bind="fd" />
          </div>
          <div class="sec">Informações de contato</div>
          <v-text-field v-model="form.celular" label="Celular* (DDD + número)" v-bind="fd" />
          <v-text-field v-model="form.email" label="E-mail" v-bind="fd" />
          <div class="sec">Sobre a vaga</div>
          <v-select v-model="form.localEstoqueId" :items="auth.lojas" item-title="nome" item-value="id" label="Unidade*" v-bind="fd" />
          <v-combobox v-model="form.cargo" :items="['Atendente','Caixa','Repositor(a)','Gerente']" label="Departamento / cargo*" v-bind="fd" />
          <v-text-field v-model.number="form.salario" label="Salário bruto*" type="number" prefix="R$" v-bind="fd" />
          <div class="d-flex ga-2">
            <v-text-field v-model="form.dataAdmissao" label="Data de admissão*" type="date" v-bind="fd" />
            <v-text-field v-model="form.dataLimite" label="Data limite do processo" type="date" v-bind="fd" />
          </div>
          <div class="d-flex ga-2 align-center">
            <v-select v-model="form.periodoExperiencia" :items="['45+45','30+60','90','Sem experiência']" label="Período de experiência" v-bind="fd" />
            <v-switch v-model="form.comissionado" label="Comissionado?" color="green" hide-details density="compact" />
          </div>
          <div v-if="lojaPedeExame(nomeLoja(form.localEstoqueId)) && (!form.rg || !form.dataNascimento)" class="text-caption text-medium-emphasis">
            Preencha RG e nascimento para já sair a mensagem do exame admissional para a Segurança do Trabalho.
          </div>
        </v-card-text>
        <v-card-actions>
          <v-btn variant="text" @click="dlgNova = false">Cancelar</v-btn><v-spacer />
          <v-btn color="green" variant="flat" :loading="salvando" @click="salvarNova">{{ form.id ? 'Salvar' : 'Salvar e enviar' }}</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Detalhe -->
    <v-dialog v-model="dlg" max-width="860" scrollable :persistent="pendente">
      <v-card v-if="det">
        <v-card-title class="d-flex align-center">
          <div>
            <div>{{ det.processo.nome }}</div>
            <div class="text-caption">#{{ det.processo.codigo }} · {{ det.processo.cargo }} · {{ status(procDet).t }}</div>
          </div>
          <v-spacer /><v-btn icon="mdi-close" variant="text" :loading="salvandoDet" @click="fechar" />
        </v-card-title>
        <v-divider />
        <v-card-text>
          <!-- Link -->
          <div v-if="aberto" class="d-flex flex-wrap ga-2 mb-3 align-center">
            <v-btn size="small" color="green" variant="tonal" prepend-icon="mdi-whatsapp" :loading="enviandoZap" @click="enviarZap">Enviar link pelo WhatsApp</v-btn>
            <v-btn size="small" color="teal" variant="tonal" prepend-icon="mdi-cellphone-message" @click="enviarMeuZap">Enviar pelo meu WhatsApp</v-btn>
            <v-btn size="small" variant="tonal" prepend-icon="mdi-content-copy" @click="copiar">Copiar mensagem com link</v-btn>
            <v-btn size="small" variant="text" prepend-icon="mdi-pencil" @click="editar">Editar vaga</v-btn>
            <span v-if="det.processo.conviteEnviadoEm" class="text-caption text-medium-emphasis">Link enviado em {{ dataHora(det.processo.conviteEnviadoEm) }}</span>
          </div>
          <div v-if="aberto" class="text-caption text-medium-emphasis mb-3" style="word-break: break-all">Link da candidata: <a :href="linkDe()" target="_blank">{{ linkDe() }}</a></div>
          <v-alert v-if="det.processo.motivo && det.processo.etapa !== 'Concluido'" density="compact" variant="tonal"
            :type="det.processo.etapa === 'Cancelado' ? 'error' : 'warning'" class="mb-3">{{ det.processo.motivo }}</v-alert>

          <PedidoExame v-if="mostraPedidoExame" :pessoa="pessoaExame" tipo="Admissional" />

          <v-alert v-if="det.processo.etapa === 'ExameAdmissional'" variant="tonal" class="mb-3" :type="asoDoc || det.processo.exameApto === true ? 'success' : 'info'">
            <template v-if="det.processo.exameApto === true">Resultado <b>Apto</b>. Clique em <b>Apto → Termos</b>, no rodapé, para liberar o contrato no link.</template>
            <template v-else-if="det.processo.exameApto === false">Resultado <b>Inapto</b>. Fale com a clínica e com o contador antes de seguir.</template>
            <template v-else-if="asoDoc">
              O ASO chegou. Abra, confira se está escrito <b>APTO</b> e confirme.
              <div class="mt-2 d-flex flex-wrap ga-2">
                <v-btn size="small" variant="outlined" prepend-icon="mdi-eye" @click="verDoc(asoDoc)">Ver o ASO</v-btn>
                <v-btn size="small" color="green" variant="flat" prepend-icon="mdi-check" :loading="salvandoDet" @click="marcarApto">Está apto</v-btn>
              </div>
            </template>
            <template v-else-if="!det.processo.exameData">Agende o exame: preencha <b>data e clínica</b> abaixo e clique em <b>Salvar</b>.</template>
            <template v-else>
              Você não precisa fazer nada agora: <b>o candidato envia a foto do ASO pelo link dele</b>. Quando chegar, aparece aqui para conferir.
              <div class="mt-2 d-flex flex-wrap ga-2">
                <v-btn size="small" color="teal" variant="flat" prepend-icon="mdi-cellphone-message" @click="enviarMeuZap">Pedir o ASO pelo meu WhatsApp</v-btn>
                <v-btn size="small" variant="outlined" prepend-icon="mdi-content-copy" @click="copiar">Copiar a mensagem</v-btn>
              </div>
            </template>
          </v-alert>

          <v-alert v-if="det.processo.etapa === 'Concluido'" :type="det.login ? 'success' : 'info'" variant="tonal" class="mb-3">
            <template v-if="det.login">
              Login no sistema: <b>{{ det.login }}</b>
              <div class="mt-2"><v-btn size="small" variant="outlined" prepend-icon="mdi-content-copy" @click="copiarAcesso">Copiar mensagem de acesso</v-btn></div>
            </template>
            <template v-else>
              Ainda sem login no sistema.
              <div class="mt-2"><v-btn size="small" color="green" variant="flat" prepend-icon="mdi-account-key" :loading="criandoLogin" @click="criarLogin">Criar login padrão</v-btn></div>
            </template>
          </v-alert>
          <v-alert v-if="det.processo.etapa === 'Aprovacao'" type="info" variant="tonal" class="mb-3">
            Ao clicar em <b>Aprovar e concluir</b>, o cadastro em <b>Colaboradores</b> é criado com estes dados, já com o <b>login</b> (nome@ecogranel.com.br, senha = 6 primeiros números do CPF). Confira antes a <b>data de admissão ({{ br(det.processo.dataAdmissao) }})</b>: ela precisa ser a do registro, que deve ser feito até o dia anterior ao início.
          </v-alert>
          <v-expansion-panels class="mb-3" variant="accordion">
            <v-expansion-panel title="Checklist de implantação (antes da 1ª contratação)">
              <v-expansion-panel-text>
                <ul class="text-caption ml-4">
                  <li v-for="c in checklist" :key="c">{{ c }}</li>
                </ul>
              </v-expansion-panel-text>
            </v-expansion-panel>
          </v-expansion-panels>
          <v-row dense>
            <v-col cols="12" md="6">
              <div class="sec">Vaga</div>
              <div class="kv"><span>CPF</span>{{ cpf(det.processo.cpf) }}</div>
              <div class="kv"><span>Celular</span>{{ fone(det.processo.celular) }}</div>
              <div class="kv"><span>Salário</span>R$ {{ Number(det.processo.salario).toLocaleString('pt-BR', { minimumFractionDigits: 2 }) }}</div>
              <div class="kv"><span>Admissão</span>{{ br(det.processo.dataAdmissao) }}</div>
              <div class="kv"><span>Prazo</span>{{ br(det.processo.dataLimite) }}</div>
              <div class="kv"><span>Experiência</span>{{ det.processo.periodoExperiencia || '—' }}</div>
              <div class="kv"><span>Comissionado</span>{{ det.processo.comissionado ? 'Sim' : 'Não' }}</div>

              <div class="sec">Dados enviados pela candidata</div>
              <div v-if="!dados" class="text-caption text-medium-emphasis">Ainda não preenchido.</div>
              <template v-else>
                <div v-for="[k, rot] in camposDados" :key="k" v-show="dados[k]" class="kv"><span>{{ rot }}</span>{{ ['dataNascimento','rgEmissao'].includes(k) ? br(dados[k]) : dados[k] }}</div>
                <div v-if="dados.dependentes?.length" class="kv"><span>Dependentes</span>
                  <div><div v-for="(x, i) in dados.dependentes" :key="i">{{ x.nome }} ({{ x.parentesco }}) {{ x.cpf }} {{ br(x.nascimento) }}</div></div>
                </div>
                <div class="text-caption text-medium-emphasis mt-1">{{ det.processo.dadosEnviadosEm ? 'Enviado em ' + dataHora(det.processo.dadosEnviadosEm) : 'Rascunho (ainda não enviado)' }}</div>
              </template>
            </v-col>

            <v-col cols="12" md="6">
              <div class="sec">Documentos</div>
              <div v-for="o in det.obrigatorios" :key="o" class="text-caption">
                <v-icon :icon="det.documentos.some((x: any) => x.tipo === o) ? 'mdi-check-circle' : 'mdi-alert-circle-outline'"
                  :color="det.documentos.some((x: any) => x.tipo === o) ? 'green' : 'orange'" size="14" /> {{ o }}
              </div>
              <v-list density="compact" class="mt-1">
                <v-list-item v-for="x in det.documentos" :key="x.id" :title="x.tipo" :subtitle="`${x.nomeOriginal} · ${x.enviadoPor}`" @click="verDoc(x)">
                  <template #prepend><v-icon :icon="x.contentType.includes('pdf') ? 'mdi-file-pdf-box' : 'mdi-image'" /></template>
                  <template #append><v-btn icon="mdi-delete-outline" size="x-small" variant="text" @click.stop="apagarDoc(x)" /></template>
                </v-list-item>
              </v-list>
              <div class="d-flex ga-2 align-center">
                <v-select v-model="tipoUp" :items="det.tiposDocumento" label="Anexar (ex.: ASO)" density="compact" hide-details variant="outlined" />
                <v-btn size="small" variant="tonal" :disabled="!tipoUp" :loading="subindo" @click="inputArq?.click()">Anexar</v-btn>
                <input ref="inputArq" type="file" accept="image/*,application/pdf" hidden @change="anexar">
              </div>

              <div class="sec">Exame admissional</div>
              <div class="d-flex ga-2">
                <v-text-field v-model="exame.data" type="datetime-local" label="Data/hora" density="compact" hide-details variant="outlined" />
                <v-select v-model="exame.apto" :items="[{ t: '—', v: null }, { t: 'Apto', v: true }, { t: 'Inapto', v: false }]" item-title="t" item-value="v"
                  label="Resultado" density="compact" hide-details variant="outlined" style="max-width:130px" />
              </div>
              <v-text-field v-model="exame.local" label="Clínica / endereço" density="compact" hide-details variant="outlined" class="mt-2" />

              <div class="sec">Contrato e termos</div>
              <div v-if="det.processo.termosAceitosEm" class="text-caption">
                ✅ Aceito em {{ dataHora(det.processo.termosAceitosEm) }} · IP {{ det.processo.termosIp }}<br>
                Vale-transporte: <b>{{ det.processo.opcaoValeTransporte }}</b><br>
                <v-btn size="small" variant="tonal" color="green" class="mt-1" prepend-icon="mdi-file-certificate-outline" @click="abrirDoc('aceito')">Contrato aceito (com registro)</v-btn>
                <v-btn size="small" variant="tonal" class="mt-1 ml-1" prepend-icon="mdi-bus" @click="abrirDoc('vt')">Declaração de vale-transporte</v-btn>
              </div>
              <v-btn v-if="det.processo.dadosEnviadosEm" size="small" variant="text" class="mt-1" prepend-icon="mdi-card-account-details-outline" @click="abrirDoc('ficha')">Ficha de admissão (vai p/ o contador)</v-btn>
              <template v-if="aberto && !det.processo.termosAceitosEm">
                <v-text-field v-model="docForm.representante" label="Quem assina pela empresa*" placeholder="Nome, cargo (ex.: sócio-administrador)"
                  density="compact" hide-details variant="outlined" class="mb-1" />
                <div class="text-caption mt-1">Políticas já entregues a ela (Anexo III — só entra o que for marcado):</div>
                <v-checkbox v-for="x in det.politicas" :key="x" v-model="docForm.politicas" :value="x" :label="x" density="compact" hide-details class="pol" />
                <v-switch v-model="docForm.bancoHoras" color="green" density="compact" hide-details label="Incluir acordo de banco de horas (Anexo I)" />
                <div v-if="docForm.bancoHoras" class="text-caption text-orange">Só use depois de o contador confirmar que a convenção coletiva permite.</div>
              </template>
              <div class="d-flex flex-wrap ga-1 mt-2">
                <v-btn v-for="x in det.documentosContrato" :key="x.chave" size="x-small" variant="outlined"
                  :prepend-icon="x.digital ? 'mdi-file-document-outline' : 'mdi-printer'" @click="abrirDoc(x.chave)">{{ x.titulo }}</v-btn>
              </div>
              <div class="text-caption text-medium-emphasis mt-1">📄 vai para ela aceitar no link · 🖨 imprimir e assinar na loja</div>
            </v-col>
          </v-row>
        </v-card-text>
        <v-divider />
        <v-card-actions v-if="aberto" class="flex-wrap">
          <v-btn color="red" variant="text" @click="cancelar">Cancelar processo</v-btn>
          <v-btn v-if="['ExameAdmissional','Aprovacao'].includes(det.processo.etapa) || (det.processo.etapa === 'DadosColaborador' && det.processo.dadosEnviadosEm)"
            variant="text" color="orange" @click="devolver">Devolver para corrigir</v-btn>
          <v-spacer />
          <v-btn color="green" variant="outlined" prepend-icon="mdi-content-save" :disabled="!pendente" :loading="salvandoDet" @click="salvarTudo">Salvar</v-btn>
          <v-btn v-if="det.processo.etapa === 'DadosColaborador'" color="green" variant="flat" :disabled="!det.processo.dadosEnviadosEm" @click="mover('ExameAdmissional')">Dados conferidos → Exame</v-btn>
          <v-btn v-if="det.processo.etapa === 'ExameAdmissional'" color="green" variant="flat" :disabled="det.processo.exameApto !== true" @click="mover('Termos')">Apto → Termos</v-btn>
          <v-btn v-if="det.processo.etapa === 'Aprovacao'" color="green" variant="flat" @click="mover('Concluido')">Aprovar e concluir</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'
import PedidoExame from './PedidoExame.vue'
import { lojaPedeExame } from './mensagemExame'

const auth = useAuthStore()
const notif = useNotifStore()
const lista = ref<any[]>([])
const busca = ref('')
const dlg = ref(false); const det = ref<any>(null)
const dlgNova = ref(false); const salvando = ref(false)
const enviandoZap = ref(false); const subindo = ref(false); const tipoUp = ref<string | null>(null)
const inputArq = ref<HTMLInputElement | null>(null)
const exame = ref<any>({ data: '', local: '', apto: null })
const docForm = ref<any>({ representante: '', politicas: [], bancoHoras: false })
const checklist = [
  'Confirmar CNAE, enquadramento sindical e a CCT/ACT vigente de cada unidade (a de Araçatuba citada venceu em 31/08/2026; Rio Claro também).',
  'Conferir piso salarial, adicionais, quebra de caixa e regras de domingos/feriados da CCT.',
  'Implantar controle de ponto confiável e política de correção de marcações.',
  'Banco de horas: só incluir o Anexo I depois de validar a convenção coletiva.',
  'Premiação: manter regulamento com critérios de desempenho superior ao ordinário e evidências de apuração.',
  'Manter PGR/GRO, inventário de riscos, plano de ação, PCMSO, ASOs, AEP, treinamentos e fichas de EPI.',
  'Entregar aviso de privacidade, política de uso de sistemas, regulamento interno e canal de denúncias.',
  'Guardar recibos, férias, benefícios, ponto, escalas, treinamentos, advertências e documentos rescisórios.',
  'Revisar contrato e anexos quando mudar legislação, CCT, função, jornada ou unidade.',
]
const fd = { density: 'compact', variant: 'outlined', hideDetails: true, class: 'mb-2' } as const

const colunas = [
  { k: 'DadosColaborador', t: 'Dados do Colaborador', cls: '' }, { k: 'ExameAdmissional', t: 'Exame Admissional', cls: '' },
  { k: 'Termos', t: 'Termos e Responsabilidades', cls: '' }, { k: 'Aprovacao', t: 'Aprovação', cls: '' },
  { k: 'Concluido', t: 'Concluídos', cls: 'text-green' }, { k: 'Cancelado', t: 'Cancelados', cls: 'text-red' },
]
const camposDados: [string, string][] = [['dataNascimento', 'Nascimento'], ['sexo', 'Sexo'], ['estadoCivil', 'Estado civil'], ['racaCor', 'Raça/cor'],
  ['escolaridade', 'Escolaridade'], ['nomeMae', 'Mãe'], ['nomePai', 'Pai'], ['naturalidade', 'Naturalidade'], ['email', 'E-mail'], ['rg', 'RG'],
  ['rgOrgao', 'Órgão'], ['rgEmissao', 'Emissão RG'], ['pis', 'PIS'], ['primeiroEmprego', '1º emprego'], ['ctpsTipo', 'CTPS'], ['ctpsNumero', 'CTPS nº'], ['ctpsSerie', 'Série'], ['ctpsUf', 'UF CTPS'],
  ['temTitulo', 'Tem título?'], ['titulo', 'Título'], ['tituloZona', 'Zona'], ['tituloSecao', 'Seção'], ['temReservista', 'Tem reservista?'], ['reservista', 'Reservista'], ['temCnh', 'Tem CNH?'], ['cnh', 'CNH'], ['temCertidao', 'Tem certidão?'], ['deficiencia', 'Deficiência'], ['cep', 'CEP'], ['logradouro', 'Rua'], ['numero', 'Nº'], ['complemento', 'Compl.'],
  ['bairro', 'Bairro'], ['cidade', 'Cidade'], ['uf', 'UF'], ['pix', 'Pix'], ['banco', 'Banco'], ['agencia', 'Agência'], ['conta', 'Conta'],
  ['emergenciaNome', 'Emergência'], ['emergenciaFone', 'Tel. emergência'], ['uniforme', 'Uniforme']]

const doCol = (k: string) => lista.value.filter(x => x.etapa === k && (!busca.value || x.nome.toLowerCase().includes(busca.value.toLowerCase())))
const asoDoc = computed(() => det.value?.documentos?.find((x: any) => x.tipo === 'ASO (exame admissional)') ?? null)
const nomeLoja = (id?: string | null) => auth.lojas.find(l => l.id === id)?.nome
const dadosCand = computed(() => { try { return JSON.parse(det.value?.processo?.dadosJson || '{}') ?? {} } catch { return {} } })
const pessoaExame = computed(() => { const p = det.value.processo
  return { nome: p.nome, cpf: p.cpf, funcao: p.cargo, rg: dadosCand.value.rg, nascimento: dadosCand.value.dataNascimento } })
// Araçatuba: até o resultado do exame sair
const mostraPedidoExame = computed(() => { const p = det.value?.processo
  return !!p && lojaPedeExame(nomeLoja(p.localEstoqueId)) && ['DadosColaborador', 'ExameAdmissional'].includes(p.etapa) && p.exameApto == null && !asoDoc.value })
const procDet = computed(() => ({ ...det.value?.processo, temAso: !!asoDoc.value }))
async function marcarApto() { exame.value.apto = true; await salvarTudo() }
const aberto = computed(() => det.value && !['Concluido', 'Cancelado'].includes(det.value.processo.etapa))
const dados = computed(() => { try { return det.value?.processo.dadosJson ? JSON.parse(det.value.processo.dadosJson) : null } catch { return null } })

function status(x: any) {
  if (x.etapa === 'Concluido') return { t: 'CONCLUÍDO', cor: 'green' }
  if (x.etapa === 'Cancelado') return { t: x.canceladoPor === 'Sistema' ? 'CANCELADO PELO SISTEMA' : 'CANCELADO PELO GESTOR', cor: 'red' }
  // No exame, quem tem a próxima ação depende do que já foi feito (agendar → candidato envia o ASO → empresa confere)
  if (x.etapa === 'ExameAdmissional') {
    if (x.exameApto === true) return { t: 'APTO — LIBERAR OS TERMOS', cor: 'green' }
    if (x.exameApto === false) return { t: 'INAPTO', cor: 'red' }
    if (x.temAso) return { t: 'ASO RECEBIDO — CONFERIR', cor: 'blue' }
    if (!x.exameData) return { t: 'AGENDAR O EXAME', cor: 'blue' }
    return { t: 'AGUARDANDO O CANDIDATO ENVIAR O ASO', cor: 'orange' }
  }
  return x.aguardandoQuem === 'Candidato' ? { t: 'AGUARDANDO O CONVIDADO', cor: 'orange' } : { t: 'AGUARDANDO A EMPRESA', cor: 'blue' }
}
const br = (s?: string) => s ? new Date(s.length <= 10 || s.includes('T00:00:00') ? s.slice(0, 10) + 'T12:00' : s).toLocaleDateString('pt-BR') : ''
const dataHora = (s: string) => new Date(s.endsWith('Z') ? s : s + 'Z').toLocaleString('pt-BR', { day: '2-digit', month: '2-digit', year: '2-digit', hour: '2-digit', minute: '2-digit' })
const ha = (s: string) => { const d = Math.floor((Date.now() - new Date(s.endsWith('Z') ? s : s + 'Z').getTime()) / 86400000); return d <= 0 ? 'hoje' : `há ${d} dia${d > 1 ? 's' : ''}` }
const fone = (c: string) => { const d = (c ?? '').replace(/\D/g, '').replace(/^55(?=\d{10,11}$)/, ''); return d.length === 11 ? `(${d.slice(0, 2)}) ${d.slice(2, 7)}-${d.slice(7)}` : d }
const cpf = (c: string) => c?.length === 11 ? `${c.slice(0, 3)}.${c.slice(3, 6)}.${c.slice(6, 9)}-${c.slice(9)}` : c

function ultimoRepresentante() { try { return localStorage.getItem('admRepresentante') ?? '' } catch { return '' } }
// Alterações ainda não salvas (contrato/exame): o rodapé tem "Salvar" e fechar no X também salva.
const salvandoDet = ref(false); const baseDoc = ref(''); const baseExame = ref('')
const docMudou = computed(() => JSON.stringify(docForm.value) !== baseDoc.value)
const exameMudou = computed(() => JSON.stringify(exame.value) !== baseExame.value)
const pendente = computed(() => !!aberto.value && (exameMudou.value || (docMudou.value && !det.value.processo.termosAceitosEm)))
async function gravarDoc() {
  await api.put(`/admissao/${det.value.processo.id}/documentacao`, docForm.value)
  baseDoc.value = JSON.stringify(docForm.value)
  try { localStorage.setItem('admRepresentante', docForm.value.representante ?? '') } catch { /* */ }
}
async function gravarPendente() {
  if (docMudou.value && !det.value.processo.termosAceitosEm) await gravarDoc()
  if (exameMudou.value) {
    await api.put(`/admissao/${det.value.processo.id}/exame`, { data: exame.value.data || null, local: exame.value.local || null, apto: exame.value.apto })
    baseExame.value = JSON.stringify(exame.value)
  }
}
async function salvarTudo() {
  salvandoDet.value = true
  try { await gravarPendente(); notif.ok('Alterações salvas.'); await recarregar() }
  catch { /* avisado */ } finally { salvandoDet.value = false }
}
async function fechar() {
  if (pendente.value) {
    salvandoDet.value = true
    try { await gravarPendente(); notif.ok('Alterações salvas.') } catch { return } finally { salvandoDet.value = false }
    carregar()
  }
  dlg.value = false
}
async function abrirDoc(chave: string) {
  const w = window.open('', '_blank')
  try {
    const r = await api.get(`/admissao/${det.value.processo.id}/documento/${chave}`, { responseType: 'text' })
    if (w) { w.document.open(); w.document.write(r.data); w.document.close() }
  } catch { w?.close() }
}
async function carregar() { lista.value = (await api.get('/admissao', { params: { empresaId: auth.empresaId } })).data }

async function abrir(id: string) {
  const mesmo = dlg.value && det.value?.processo.id === id
  const manterDoc = mesmo && docMudou.value, manterExame = mesmo && exameMudou.value
  det.value = (await api.get(`/admissao/${id}`)).data
  const p = det.value.processo
  if (!manterDoc) docForm.value = { representante: p.representante ?? ultimoRepresentante(),
    politicas: (p.politicasEntregues ?? '').split('|').filter(Boolean), bancoHoras: p.bancoHoras }
  if (!manterDoc) baseDoc.value = JSON.stringify(docForm.value)
  if (!manterExame) exame.value = { data: p.exameData ? p.exameData.slice(0, 16) : '', local: p.exameLocal ?? '', apto: p.exameApto }
  if (!manterExame) baseExame.value = JSON.stringify(exame.value)
  dlg.value = true
}
const recarregar = async () => { await carregar(); if (det.value) await abrir(det.value.processo.id) }

const form = ref<any>({})
function abrirNova() {
  form.value = { id: null, cpf: '', nome: '', rg: '', dataNascimento: '', celular: '', email: '', localEstoqueId: auth.lojaAtualId ?? auth.lojas[0]?.id, cargo: 'Atendente',
    salario: null, dataAdmissao: '', dataLimite: '', periodoExperiencia: '45+45', comissionado: false }
  dlgNova.value = true
}
function editar() {
  const p = det.value.processo
  form.value = { id: p.id, cpf: p.cpf, nome: p.nome, rg: dadosCand.value.rg ?? '', dataNascimento: dadosCand.value.dataNascimento ?? '', celular: p.celular, email: p.email, localEstoqueId: p.localEstoqueId, cargo: p.cargo,
    salario: p.salario, dataAdmissao: p.dataAdmissao.slice(0, 10), dataLimite: p.dataLimite.slice(0, 10), periodoExperiencia: p.periodoExperiencia, comissionado: p.comissionado }
  dlgNova.value = true
}
async function salvarNova() {
  const f = form.value
  if (!f.dataAdmissao) { notif.erro('Informe a data de admissão.'); return }
  salvando.value = true
  try {
    const body = { ...f, empresaId: auth.empresaId, dataLimite: f.dataLimite || null, rg: f.rg || null, dataNascimento: f.dataNascimento || null, salario: Number(f.salario) || 0 }
    if (f.id) { await api.put(`/admissao/${f.id}`, body); dlgNova.value = false; await recarregar() }
    else {
      const r = await api.post('/admissao', body)
      dlgNova.value = false; await carregar(); await abrir(r.data.id); await enviarZap()
    }
  } catch { /* avisado */ } finally { salvando.value = false }
}

const linkDe = () => `${window.location.origin}/#/admissao/${det.value.processo.token}`
// Abre o WhatsApp (web/celular) do próprio gestor com a mensagem pronta — para quando o envio pelo sistema não chega.
function mensagemConvite() {
  const p = det.value.processo
  const nome = (p.nome ?? '').split(' ')[0]
  return p.etapa === 'ExameAdmissional'
    ? `Olá, ${nome}! Depois de fazer o exame admissional, envie a foto do ASO (o atestado que a clínica entrega) por este link: ${linkDe()}`
    : `Olá, ${nome}! Segue o link para preencher seus dados e enviar os documentos da sua admissão na EcoGranel: ${linkDe()}`
}
function enviarMeuZap() {
  const p = det.value.processo
  const msg = mensagemConvite()
  let fone = String(p.celular ?? '').replace(/\D/g, '')
  if (fone && !fone.startsWith('55')) fone = '55' + fone
  window.open(`https://wa.me/${fone}?text=${encodeURIComponent(msg)}`, '_blank')
}
async function copiar() {
  const msg = mensagemConvite()
  try { await navigator.clipboard.writeText(msg); notif.ok('Mensagem com o link copiada — é só colar na conversa.') } catch { prompt('Copie a mensagem:', msg) }
}
const criandoLogin = ref(false)
async function criarLogin() {
  criandoLogin.value = true
  try { const r = (await api.post(`/admissao/${det.value.processo.id}/criar-login`)).data; notif.ok(`Login criado: ${r.login}`); await recarregar() }
  catch { /* avisado */ } finally { criandoLogin.value = false }
}
async function copiarAcesso() {
  const nome = (det.value.processo.nome ?? '').split(' ')[0]
  const msg = `Olá, ${nome}! Seu acesso ao sistema da EcoGranel:\n${window.location.origin}\nE-mail: ${det.value.login}\nSenha: os 6 primeiros números do seu CPF\nNo primeiro acesso, o sistema pede para você criar a sua própria senha.\n\nNão passe sua senha para ninguém.`
  try { await navigator.clipboard.writeText(msg); notif.ok('Mensagem de acesso copiada.') } catch { prompt('Copie a mensagem:', msg) }
}
async function enviarZap() {
  enviandoZap.value = true
  try { await api.post(`/admissao/${det.value.processo.id}/enviar-whatsapp`, { urlBase: window.location.origin }); notif.ok('Link enviado pelo WhatsApp da loja.'); await recarregar() }
  catch { /* mensagem já mostrada; dá para copiar */ } finally { enviandoZap.value = false }
}

async function mover(etapa: string) {
  const p = det.value.processo
  await gravarPendente()
  // nome sugerido (do último contrato) ainda não gravado neste processo
  if (!p.termosAceitosEm && !p.representante && docForm.value.representante) await gravarDoc()
  const r = (await api.post(`/admissao/${det.value.processo.id}/avancar`, { etapa })).data
  const fim: Record<string, string> = {
    criado: 'Admissão concluída e colaborador cadastrado. Login criado: ' + r?.login,
    reativado: 'Admissão concluída e cadastro antigo reativado (readmissão). Login criado: ' + r?.login,
    existente: 'Admissão concluída. Já existe um colaborador ativo com este CPF — confira os dados em RH → Colaboradores.',
  }
  if (r?.colaborador && !r.login) notif.erro('Admissão concluída, mas o login não foi criado (CPF inválido). Crie em RH → Colaboradores.')
  else notif.ok(fim[r?.colaborador] ?? 'Processo atualizado.')
  await recarregar()
}
async function devolver() {
  const motivo = prompt('O que a candidata precisa corrigir?'); if (!motivo) return
  await api.post(`/admissao/${det.value.processo.id}/devolver`, { etapa: det.value.processo.etapa === 'Aprovacao' ? 'Termos' : 'DadosColaborador', motivo })
  notif.ok('Devolvido para a candidata. Avise-a pelo WhatsApp.'); await recarregar()
}
async function cancelar() {
  const motivo = prompt('Motivo do cancelamento (opcional):'); if (motivo === null) return
  await api.post(`/admissao/${det.value.processo.id}/cancelar`, { etapa: 'Cancelado', motivo: motivo || null }); dlg.value = false; await carregar()
}
async function anexar(ev: Event) {
  const el = ev.target as HTMLInputElement; const arq = el.files?.[0]; el.value = ''
  if (!arq || !tipoUp.value) return
  subindo.value = true
  try { const f = new FormData(); f.append('tipo', tipoUp.value); f.append('arquivo', arq); await api.post(`/admissao/${det.value.processo.id}/documentos`, f, { timeout: 120000 }); await recarregar() }
  catch { /* avisado */ } finally { subindo.value = false }
}
async function verDoc(x: any) {
  const r = await api.get(`/admissao/documentos/${x.id}/arquivo`, { responseType: 'blob' })
  window.open(URL.createObjectURL(r.data), '_blank')
}
async function apagarDoc(x: any) {
  if (!confirm(`Excluir "${x.tipo}"?`)) return
  await api.delete(`/admissao/documentos/${x.id}`); await recarregar()
}

onMounted(carregar)
</script>

<style scoped>
.quadro { display: flex; gap: 12px; overflow-x: auto; padding-bottom: 8px; align-items: flex-start; }
.coluna { min-width: 250px; width: 250px; flex-shrink: 0; background: rgba(0,0,0,.03); border-radius: 10px; padding: 8px; min-height: 300px; }
.col-tit { font-size: 13px; font-weight: 700; margin: 2px 4px 8px; }
.cartao { cursor: pointer; background: rgb(var(--v-theme-surface)); }
.sec { font-size: 11px; font-weight: 700; text-transform: uppercase; letter-spacing: .05em; color: #2e7d32; margin: 12px 0 4px; }
.kv { display: flex; gap: 8px; font-size: 13px; padding: 1px 0; }
.pol :deep(.v-label) { font-size: 12px; }
.kv > span { min-width: 110px; color: rgba(0,0,0,.55); }
</style>
