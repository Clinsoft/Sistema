<template>
  <div class="pa-4">
    <div class="d-flex flex-wrap align-center ga-3 mb-4">
      <div>
        <div class="text-h5 font-weight-bold">Documentos da Empresa</div>
        <div class="text-caption text-medium-emphasis">PGR (NR-1), PCMSO (NR-7) e Regulamento interno — com validade e alerta nas Pendências do RH</div>
      </div>
      <v-spacer />
      <v-btn color="primary" prepend-icon="mdi-plus" @click="novo('PGR')">Adicionar documento</v-btn>
    </div>

    <v-row>
      <v-col v-for="t in tipos" :key="t.tipo" cols="12" md="4">
        <v-card variant="outlined" class="h-100">
          <v-card-title class="d-flex align-center text-subtitle-1 font-weight-bold">
            <v-icon :icon="t.icone" color="primary" class="mr-2" />{{ t.titulo }}
            <v-spacer />
            <v-btn size="small" variant="tonal" prepend-icon="mdi-plus" @click="novo(t.tipo)">{{ t.tipo === 'Regulamento' ? 'Criar' : 'Adicionar' }}</v-btn>
          </v-card-title>
          <v-card-text>
            <div class="text-caption text-medium-emphasis mb-2">{{ t.ajuda }}</div>
            <div v-if="!docsDe(t.tipo).length" class="text-caption text-error">Não cadastrado.</div>
            <div v-for="d in docsDe(t.tipo)" :key="d.id" class="d-flex align-center ga-1 py-1" style="border-bottom: 1px solid rgba(0,0,0,.06)">
              <div class="flex-grow-1">
                <div class="text-body-2 font-weight-medium">{{ d.titulo }}</div>
                <div class="text-caption text-medium-emphasis">{{ fmtD(d.data) }}<span v-if="d.responsavel"> · {{ d.responsavel }}</span></div>
                <v-chip v-if="d.validade" size="x-small" :color="corValidade(d.validade)" variant="tonal">
                  {{ d.validade < hojeIso ? 'venceu' : 'vale até' }} {{ fmtD(d.validade) }}
                </v-chip>
              </div>
              <v-btn v-if="d.temArquivo" icon="mdi-paperclip" size="x-small" variant="text" color="success" :title="d.arquivoNome" @click="baixar(d)" />
              <v-btn icon="mdi-upload" size="x-small" variant="text" title="Anexar arquivo" @click="escolherArquivo(d)" />
              <v-btn v-if="d.tipo === 'Regulamento'" icon="mdi-printer" size="x-small" variant="text" title="Imprimir" @click="imprimir(d)" />
              <v-btn icon="mdi-pencil" size="x-small" variant="text" @click="editar(d)" />
              <v-btn icon="mdi-delete" size="x-small" variant="text" color="error" @click="excluir(d)" />
            </div>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>

    <!-- assinaturas do regulamento -->
    <template v-if="regulamento">
      <div class="text-h6 font-weight-bold mt-6 mb-2">Assinaturas do regulamento interno</div>
      <v-card variant="outlined">
        <v-table density="comfortable">
          <thead><tr><th>Colaboradora</th><th>Situação</th><th class="text-right">Ações</th></tr></thead>
          <tbody>
            <tr v-for="a in assinaturas" :key="a.id">
              <td>{{ a.nome }}</td>
              <td>
                <v-chip v-if="a.assinadoEm" size="small" color="success" variant="tonal">Assinado em {{ fmtD(a.assinadoEm) }}</v-chip>
                <v-chip v-else size="small" color="error" variant="tonal">Falta assinar</v-chip>
              </td>
              <td class="text-right text-no-wrap">
                <v-btn size="small" variant="text" prepend-icon="mdi-printer" @click="imprimir(regulamento, a)">Imprimir p/ assinar</v-btn>
                <v-btn v-if="!a.assinadoEm" size="small" variant="tonal" color="success" prepend-icon="mdi-check" @click="marcarAssinado(a)">Marcar assinado</v-btn>
              </td>
            </tr>
          </tbody>
        </v-table>
      </v-card>
      <div class="text-caption text-medium-emphasis mt-1">Depois de marcar, anexe a via assinada na Pasta da Colaboradora (Documentos → Regulamento interno).</div>
    </template>

    <input ref="inputArq" type="file" accept="image/*,application/pdf" style="display:none" @change="enviarArquivo" />

    <v-dialog v-model="dlg" :max-width="form?.tipo === 'Regulamento' ? 900 : 520">
      <v-card v-if="form">
        <v-card-title>{{ form.id ? 'Editar' : 'Adicionar' }} documento</v-card-title>
        <v-card-text>
          <v-select v-model="form.tipo" :items="tipos.map(t => ({ title: t.titulo, value: t.tipo }))" label="Tipo" density="compact"
            :disabled="!!form.id" @update:model-value="aoTrocarTipo" />
          <v-text-field v-model="form.titulo" label="Título" density="compact" />
          <v-row dense>
            <v-col cols="6"><v-text-field v-model="form.data" type="date" label="Data / vigência a partir de" density="compact" /></v-col>
            <v-col cols="6"><v-text-field v-model="form.validade" type="date" label="Validade (revisão)" density="compact" clearable /></v-col>
          </v-row>
          <v-text-field v-if="form.tipo !== 'Regulamento'" v-model="form.responsavel" label="Responsável (clínica / médico / engenheiro)" density="compact" />
          <v-textarea v-if="form.tipo === 'Regulamento'" v-model="form.texto" label="Texto do regulamento" rows="18" density="compact"
            style="font-family: monospace" />
          <div v-if="form.tipo === 'Regulamento'" class="text-caption text-medium-emphasis">
            Modelo preenchido como ponto de partida — revise com o contador/advogado antes de usar. Depois de salvo, anexe o arquivo de cada documento pelo ⬆.
          </div>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="dlg = false">Cancelar</v-btn>
          <v-btn color="primary" variant="flat" :loading="salvando" @click="salvar">Salvar</v-btn>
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

const auth = useAuthStore()
const notif = useNotifStore()
const docs = ref<any[]>([])
const assinaturas = ref<any[]>([])
const empresa = ref<any>(null)
const hoje = new Date(Date.now() - new Date().getTimezoneOffset() * 60000)
const hojeIso = hoje.toISOString().slice(0, 10)
const fmtD = (s: string) => s ? s.slice(0, 10).split('-').reverse().join('/') : ''
const corValidade = (v: string) => { const d = (new Date(v).getTime() - hoje.getTime()) / 86400000; return d < 0 ? 'error' : d <= 45 ? 'orange-darken-2' : 'success' }
const tipos = [
  { tipo: 'PGR', titulo: 'PGR', icone: 'mdi-shield-alert-outline', ajuda: 'Programa de Gerenciamento de Riscos (NR-1). Feito pela clínica/engenheiro de segurança; revisão a cada 2 anos ou quando mudar o ambiente.' },
  { tipo: 'PCMSO', titulo: 'PCMSO', icone: 'mdi-stethoscope', ajuda: 'Programa de Controle Médico (NR-7). Feito pelo médico do trabalho; define os exames e a periodicidade. Relatório anual.' },
  { tipo: 'Regulamento', titulo: 'Regulamento interno', icone: 'mdi-book-open-variant', ajuda: 'Regras da casa assinadas por cada colaboradora — base para advertências.' },
]
const docsDe = (t: string) => docs.value.filter(d => d.tipo === t)
const regulamento = computed(() => docsDe('Regulamento')[0] ?? null)

async function carregar() {
  try {
    docs.value = (await api.get('/rh-form/documentos', { params: { empresaId: auth.empresaId } })).data
    if (regulamento.value) assinaturas.value = (await api.get('/rh-form/regulamento/assinaturas', { params: { empresaId: auth.empresaId } })).data
  } catch { notif.erro('Erro ao carregar.') }
}

const dlg = ref(false)
const salvando = ref(false)
const form = ref<any>(null)
const mais = (anos: number) => { const d = new Date(hojeIso + 'T12:00'); d.setFullYear(d.getFullYear() + anos); return d.toISOString().slice(0, 10) }
function novo(tipo: string) {
  form.value = { id: null, tipo, titulo: '', data: hojeIso, validade: '', responsavel: '', texto: '' }
  aoTrocarTipo(tipo)
  dlg.value = true
}
function aoTrocarTipo(tipo: string) {
  const f = form.value
  if (f.id) return
  if (tipo === 'PGR') { f.titulo = `PGR ${hoje.getFullYear()}`; f.validade = mais(2) }
  if (tipo === 'PCMSO') { f.titulo = `PCMSO ${hoje.getFullYear()}`; f.validade = mais(1) }
  if (tipo === 'Regulamento') { f.titulo = 'Regulamento Interno'; f.validade = ''; if (!f.texto) f.texto = MODELO }
}
function editar(d: any) { form.value = { ...d, validade: d.validade ?? '', responsavel: d.responsavel ?? '', texto: d.texto ?? '' }; dlg.value = true }
async function salvar() {
  salvando.value = true
  try {
    const f = form.value
    const body = { empresaId: auth.empresaId, tipo: f.tipo, titulo: f.titulo, data: f.data, validade: f.validade || null, responsavel: f.responsavel, texto: f.texto }
    if (f.id) await api.put(`/rh-form/documentos/${f.id}`, body)
    else await api.post('/rh-form/documentos', body)
    dlg.value = false
    await carregar()
  } catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao salvar.') }
  finally { salvando.value = false }
}
async function excluir(d: any) {
  if (!confirm(`Excluir "${d.titulo}"?`)) return
  try { await api.delete(`/rh-form/documentos/${d.id}`); await carregar() } catch { notif.erro('Erro ao excluir.') }
}
const inputArq = ref<HTMLInputElement | null>(null)
let alvo: any = null
function escolherArquivo(d: any) { alvo = d; inputArq.value?.click() }
async function enviarArquivo(ev: Event) {
  const f = (ev.target as HTMLInputElement).files?.[0]
  ;(ev.target as HTMLInputElement).value = ''
  if (!f || !alvo) return
  const fd = new FormData(); fd.append('arquivo', f)
  try { await api.post(`/rh-form/documentos/${alvo.id}/arquivo`, fd); notif.ok('Arquivo anexado.'); await carregar() }
  catch (e: any) { notif.erro(e?.response?.data?.mensagem ?? 'Erro ao enviar.') }
}
async function baixar(d: any) {
  try { const x = await api.get(`/rh-form/documentos/${d.id}/arquivo`, { responseType: 'blob' }); window.open(URL.createObjectURL(x.data), '_blank') }
  catch { notif.erro('Arquivo não encontrado.') }
}
async function marcarAssinado(a: any) {
  try { await api.post('/rh-form/regulamento/assinar', { empresaId: auth.empresaId, usuarioId: a.id, data: hojeIso }); await carregar() }
  catch { notif.erro('Erro ao marcar.') }
}

const esc = (s: any) => String(s ?? '').replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' } as any)[c])
async function imprimir(d: any, colab?: any) {
  if (!empresa.value) { try { empresa.value = (await api.get('/rh-pasta/empresa', { params: { empresaId: auth.empresaId } })).data ?? {} } catch { empresa.value = {} } }
  const e = empresa.value
  const html = `<!DOCTYPE html><html><head><meta charset="utf-8"><title>${esc(d.titulo)}</title>
<style>body{font-family:Arial,sans-serif;font-size:12.5px;line-height:1.5;margin:36px 52px;color:#111}h1{font-size:16px;text-align:center;margin:14px 0 18px}
.emp{text-align:center;font-size:12px}.txt{white-space:pre-wrap}.ass{display:flex;justify-content:space-between;gap:40px;margin-top:50px}
.ass div{flex:1;border-top:1px solid #111;text-align:center;padding-top:4px;font-size:12px}</style></head><body>
<div class="emp"><b>${esc(e.razaoSocial || e.nomeFantasia || 'EcoGranel')}</b>${e.cnpj ? ` — CNPJ ${esc(e.cnpj)}` : ''}</div>
<h1>${esc(d.titulo).toUpperCase()}</h1><div class="txt">${esc(d.texto)}</div>
${colab ? `<p style="margin-top:28px">Declaro que recebi uma cópia, li e estou ciente das regras deste Regulamento Interno, comprometendo-me a cumpri-las.</p>
<p>Colaborador(a): <b>${esc(colab.nome)}</b>${colab.cpf ? ` — CPF ${esc(colab.cpf)}` : ''} — Data: ____/____/______</p>
<div class="ass"><div>Empresa</div><div>${esc(colab.nome)}</div></div>` : ''}
<script>window.onload=()=>window.print()<\/script></body></html>`
  const w = window.open('', '_blank')
  if (!w) { notif.erro('Libere pop-ups para imprimir.'); return }
  w.document.write(html); w.document.close()
}

const MODELO = `1. OBJETIVO
Este regulamento reúne as regras de convivência e trabalho da empresa. Ele complementa o contrato de trabalho e a CLT e vale para todas as colaboradoras e colaboradores.

2. JORNADA E PONTUALIDADE
2.1. Cumprir o horário da escala publicada no sistema. A escala do mês deve ser conferida e aceita no sistema.
2.2. Registrar o ponto na entrada, saída e intervalos. É proibido registrar o ponto de outra pessoa.
2.3. Atrasos e saídas antecipadas devem ser avisados ao gestor com antecedência, sempre que possível.
2.4. Trocas de horário ou folga só com autorização do gestor, registradas na escala.
2.5. Horas extras só quando solicitadas ou autorizadas pelo gestor.

3. FALTAS E ATESTADOS
3.1. A falta deve ser comunicada ao gestor até o início do expediente.
3.2. Atestado médico deve ser enviado pelo sistema em até 48 horas. Sem o envio no prazo, o dia é considerado falta.

4. APRESENTAÇÃO E UNIFORME
4.1. Usar o uniforme fornecido, limpo e completo, durante todo o expediente.
4.2. Cabelos presos e protegidos (touca) ao manipular ou fracionar alimentos; unhas curtas e sem esmalte; sem adornos (anéis, pulseiras, relógios) na manipulação.
4.3. O uniforme e os EPIs são de uso exclusivo no trabalho e devem ser devolvidos no desligamento.

5. CELULAR E USO PESSOAL
5.1. O celular pessoal deve ficar guardado durante o atendimento, sendo usado apenas nos intervalos ou em caso de necessidade, com conhecimento do gestor.
5.2. É proibido fotografar ou divulgar dados de clientes, preços internos, relatórios ou informações da empresa.

6. ATENDIMENTO
6.1. Atender todos os clientes com cordialidade e respeito.
6.2. Responder às mensagens de WhatsApp da loja dentro do prazo definido pela empresa.

7. CAIXA E DINHEIRO
7.1. Abrir e fechar o caixa no sistema, conferindo os valores.
7.2. Toda venda deve ser registrada no sistema, com emissão do cupom.
7.3. Diferenças de caixa devem ser informadas ao gestor no fechamento. Diferenças decorrentes de descumprimento de procedimento poderão ser descontadas, nos termos do art. 462 da CLT e quando previsto em contrato.
7.4. Sangrias e suprimentos só com registro no sistema.

8. ESTOQUE, VALIDADE E HIGIENE
8.1. Seguir a regra "primeiro que vence, primeiro que sai" (FEFO) e retirar da venda produtos vencidos ou impróprios.
8.2. Manter a loja, os recipientes de granel e os utensílios limpos, conforme as boas práticas de manipulação.
8.3. Registrar no sistema entradas, perdas e ajustes de estoque.

9. COMPRAS E DESCONTOS DE FUNCIONÁRIO
9.1. Compras da colaboradora devem ser registradas no sistema como qualquer venda, passadas por outra pessoa quando possível.
9.2. É proibido consumir produtos da loja sem registro.

10. CONDUTA
10.1. Tratar colegas, gestores, clientes e fornecedores com respeito. Não são tolerados assédio, discriminação ou agressão de qualquer tipo.
10.2. É proibido trabalhar sob efeito de álcool ou drogas.

11. MEDIDAS DISCIPLINARES
11.1. O descumprimento deste regulamento pode gerar, conforme a gravidade: advertência verbal, advertência escrita, suspensão e, nos casos previstos no art. 482 da CLT, dispensa por justa causa.
11.2. As medidas são registradas no sistema e aplicadas logo após o conhecimento do fato.

12. DISPOSIÇÕES FINAIS
12.1. Dúvidas devem ser tratadas com o gestor da loja.
12.2. Este regulamento pode ser atualizado; as alterações serão comunicadas e assinadas novamente.`

onMounted(carregar)
</script>
