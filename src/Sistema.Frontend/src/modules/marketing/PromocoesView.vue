<template>
  <div>
    <div class="d-flex align-center mb-4">
      <div>
        <div class="text-h6 font-weight-bold">Promoções</div>
        <div class="text-caption text-medium-emphasis">Descontos, combos e campanhas promocionais</div>
      </div>
      <v-spacer />
      <v-btn v-if="!ehAtendente" color="primary" prepend-icon="mdi-plus" @click="abrirNova">Nova Promoção</v-btn>
    </div>

    <GuiaPassos
      id="promocoes"
      titulo="Como usar as Promoções"
      :passos="[
        'Clique em <b>Nova Promoção</b> e escolha o <b>tipo</b> (Desconto, Leve X Pague Y, Progressivo, Combo, Pix, Aniversariante). Preencha nome, tipo de desconto (%/R$), valor, período e limite de usos.',
        'Em <b>Aplicação</b>, defina se vale para <b>todos os produtos</b> ou para uma categoria/marca/produto específico. Marque <b>Exclusivo do Clube</b> ou <b>Acumulável</b> conforme a regra.',
        'Na tabela, cada promoção mostra desconto, período, usos e <b>status</b> (Agendada antes do início, Ativa no período, Encerrada após o fim). Use ✏️ para <b>editar</b>, ⏸/▶ para <b>ativar/encerrar</b> e 🗑️ para <b>excluir</b>.',
        'Clique no ícone 🎨 para <b>gerar as artes</b> (Feed, Story e Banner) da promoção e baixá-las em PNG para publicar nas redes.',
      ]"
    />

    <!-- Filtros -->
    <v-card rounded="xl" elevation="1" class="mb-4 pa-3">
      <v-row dense align="center">
        <v-col cols="12" md="4">
          <v-text-field v-model="busca" placeholder="Buscar promoção..."
            prepend-inner-icon="mdi-magnify" variant="outlined" density="compact" hide-details clearable />
        </v-col>
        <v-col cols="12" md="3">
          <v-select v-model="filtroTipo" :items="[{title:'Todos os tipos',value:null},...tiposPromocao.map(t=>({title:t.label,value:t.value}))]"
            label="Tipo" variant="outlined" density="compact" hide-details />
        </v-col>
        <v-col cols="12" md="3">
          <v-select v-model="filtroStatus" :items="[{title:'Todas',value:null},{title:'Ativas',value:'Ativa'},{title:'Agendadas',value:'Agendada'},{title:'Encerradas',value:'Encerrada'}]"
            label="Status" variant="outlined" density="compact" hide-details />
        </v-col>
      </v-row>
    </v-card>

    <!-- Tabela -->
    <v-card rounded="xl" elevation="1">
      <v-data-table :headers="headers" :items="promocoes" :loading="carregando" density="compact" hover>
        <template #item.nome="{ item }">
          <div class="font-weight-medium">{{ item.nome }}</div>
          <div class="d-flex align-center gap-1 mt-1">
            <v-chip :color="corTipo(item.tipo)" size="x-small" variant="tonal">{{ labelTipo(item.tipo) }}</v-chip>
            <v-chip size="x-small" variant="tonal" :color="item.localEstoqueId ? 'blue-grey' : 'grey'">
              <v-icon size="x-small" class="mr-1">mdi-store-outline</v-icon>{{ nomeLoja(item.localEstoqueId) }}
            </v-chip>
            <v-chip v-if="item.apenasClube" color="purple" size="x-small" variant="tonal">
              <v-icon size="x-small" class="mr-1">mdi-star</v-icon>Clube
            </v-chip>
          </div>
        </template>
        <template #item.desconto="{ item }">
          <span v-if="item.tipo === 'Sorteio'" class="font-weight-bold text-deep-purple">
            {{ item.cumulativo ? '1 nº a cada' : 'cupom ≥' }} R$ {{ fmt(item.valorMinimoPedido) }}
          </span>
          <span v-else class="font-weight-bold text-error">
            {{ item.tipoDesconto === 'Percentual' ? item.desconto + '%' : 'R$ ' + fmt(item.desconto) }}
          </span>
        </template>
        <template #item.periodo="{ item }">
          <div class="text-caption">
            {{ fmtData(item.dataInicio) }} até {{ item.dataFim ? fmtData(item.dataFim) : '∞' }}
          </div>
        </template>
        <template #item.status="{ item }">
          <v-chip :color="corStatus(item.status)" size="small" variant="tonal">{{ item.status }}</v-chip>
        </template>
        <template #item.acoes="{ item }">
          <v-btn v-if="item.tipo === 'Sorteio'" size="small" variant="tonal" color="deep-purple" class="mr-1"
            prepend-icon="mdi-ticket-confirmation-outline" @click="abrirSorteio(item)">
            Sortear ganhador
          </v-btn>
          <v-btn v-else size="small" variant="tonal" color="purple" class="mr-1"
            prepend-icon="mdi-palette" @click="abrirArtes(item)">
            Gerar Artes
          </v-btn>
          <template v-if="!ehAtendente">
            <v-btn icon="mdi-pencil" size="x-small" variant="text" color="primary" @click="editar(item)" />
            <v-btn :icon="item.status === 'Ativa' ? 'mdi-pause' : 'mdi-play'" size="x-small" variant="text"
              :color="item.status === 'Ativa' ? 'warning' : 'success'" @click="alternarStatus(item)" />
            <v-btn icon="mdi-delete" size="x-small" variant="text" color="error" @click="excluir(item.id)" />
          </template>
        </template>
      </v-data-table>
    </v-card>

    <!-- Dialog Nova/Editar Promoção -->
    <v-dialog v-model="dialog" max-width="720" persistent>
      <v-card rounded="xl" style="display:flex;flex-direction:column;max-height:90vh">
        <div class="cad-header">
          <div class="d-flex align-center gap-3">
            <v-avatar color="error" size="40">
              <v-icon color="white">mdi-tag-multiple</v-icon>
            </v-avatar>
            <div>
              <div class="text-subtitle-1 font-weight-bold">{{ editando ? 'Editar Promoção' : 'Nova Promoção' }}</div>
              <div class="text-caption text-medium-emphasis">{{ labelTipo(form.tipo) }}</div>
            </div>
          </div>
          <v-btn icon="mdi-close" variant="text" density="compact" @click="dialog = false" />
        </div>

        <v-card-text class="pa-0" style="overflow-y:auto">
          <div class="cad-body">
            <!-- Tipo de promoção -->
            <div class="cad-secao">
              <div class="cad-secao-header">
                <v-icon size="14">mdi-tag-outline</v-icon>
                Tipo de Promoção
              </div>
              <div class="cad-secao-body">
                <v-row dense>
                  <v-col v-for="t in tiposPromocao" :key="t.value" cols="6" md="4">
                    <v-card
                      :variant="form.tipo === t.value ? 'tonal' : 'outlined'"
                      :color="form.tipo === t.value ? t.cor : undefined"
                      rounded="lg" class="pa-3 text-center cursor-pointer"
                      @click="form.tipo = t.value">
                      <v-icon :icon="t.icon" :color="form.tipo === t.value ? t.cor : 'grey'" class="mb-1" />
                      <div class="text-caption font-weight-medium">{{ t.label }}</div>
                    </v-card>
                  </v-col>
                </v-row>
              </div>
            </div>

            <!-- Dados gerais -->
            <div class="cad-secao">
              <div class="cad-secao-header">
                <v-icon size="14">mdi-information-outline</v-icon>
                Dados Gerais
              </div>
              <div class="cad-secao-body">
                <v-row dense>
                  <v-col cols="12">
                    <v-text-field v-model="form.nome" label="Nome da Promoção *"
                      variant="outlined" density="compact" :rules="[r => !!r || 'Obrigatório']" />
                  </v-col>
                  <v-col cols="12" md="4" v-if="form.tipo !== 'Sorteio'">
                    <v-select v-model="form.tipoDesconto"
                      :items="[{title:'Percentual (%)',value:'Percentual'},{title:'Valor fixo (R$)',value:'ValorFixo'}]"
                      label="Tipo de desconto" variant="outlined" density="compact" />
                  </v-col>
                  <v-col cols="12" md="4" v-if="form.tipo !== 'Sorteio'">
                    <v-text-field v-model.number="form.desconto" label="Desconto *"
                      type="number" :suffix="form.tipoDesconto === 'Percentual' ? '%' : 'R$'"
                      variant="outlined" density="compact" />
                  </v-col>
                  <v-col cols="12" md="4" v-if="form.tipo !== 'Sorteio'">
                    <v-text-field v-model.number="form.limiteUso" label="Limite de usos (0 = ilimitado)"
                      type="number" variant="outlined" density="compact" />
                  </v-col>
                  <v-col cols="12" md="6">
                    <v-text-field v-model="form.dataInicio" label="Início *"
                      type="date" variant="outlined" density="compact" />
                  </v-col>
                  <v-col cols="12" md="6">
                    <v-text-field v-model="form.dataFim" label="Fim (vazio = sem vencimento)"
                      type="date" variant="outlined" density="compact" clearable />
                  </v-col>
                </v-row>
              </div>
            </div>

            <!-- Regras específicas por tipo -->
            <div class="cad-secao" v-if="form.tipo === 'LeveXPagueY'">
              <div class="cad-secao-header"><v-icon size="14">mdi-cart-arrow-right</v-icon> Regra Leve X Pague Y</div>
              <div class="cad-secao-body">
                <v-row dense>
                  <v-col cols="6">
                    <v-text-field v-model.number="form.qtdeLeve" label="Quantidade no carrinho (Leve)"
                      type="number" variant="outlined" density="compact" />
                  </v-col>
                  <v-col cols="6">
                    <v-text-field v-model.number="form.qtdePague" label="Quantidade cobrada (Pague)"
                      type="number" variant="outlined" density="compact" />
                  </v-col>
                </v-row>
              </div>
            </div>

            <div class="cad-secao" v-if="form.tipo === 'DescontoProgressivo'">
              <div class="cad-secao-header"><v-icon size="14">mdi-chart-line</v-icon> Desconto Progressivo</div>
              <div class="cad-secao-body">
                <v-row dense>
                  <v-col cols="6">
                    <v-text-field v-model.number="form.valorMinimoPedido" label="Valor mínimo do pedido (R$)"
                      type="number" prefix="R$" variant="outlined" density="compact" />
                  </v-col>
                </v-row>
              </div>
            </div>

            <div class="cad-secao" v-if="form.tipo === 'Sorteio'">
              <div class="cad-secao-header"><v-icon size="14">mdi-ticket-confirmation-outline</v-icon> Sorteio</div>
              <div class="cad-secao-body">
                <v-row dense>
                  <v-col cols="12" md="6">
                    <v-text-field v-model.number="form.valorMinimoPedido"
                      label="Valor mínimo da compra p/ ganhar cupom (R$)"
                      type="number" prefix="R$" variant="outlined" density="compact"
                      hint="Compra abaixo deste valor não participa" persistent-hint />
                  </v-col>
                  <v-col cols="12" md="6">
                    <v-switch v-model="form.cumulativo" color="deep-purple" density="compact" hide-details
                      label="1 número a cada múltiplo desse valor" />
                    <div class="text-caption text-medium-emphasis">
                      {{ form.cumulativo ? 'Ex.: mínimo R$ 80, compra de R$ 160 = 2 números.' : 'Desligado: 1 número por compra.' }}
                    </div>
                  </v-col>
                  <v-col cols="12">
                    <v-textarea v-model="form.textoCupom" label="Regras impressas no cupom (opcional)"
                      variant="outlined" density="compact" rows="4" counter="1000" maxlength="1000" />
                  </v-col>
                </v-row>
                <div class="text-caption text-medium-emphasis mt-2">
                  O <b>nome da promoção</b> é o prêmio (ex.: "Cesta Básica de Aniversário"). No PDV, ao
                  atingir o valor mínimo, aparece o aviso para preencher os dados do cliente e imprimir o cupom.
                </div>
              </div>
            </div>

            <!-- Aplicação -->
            <div class="cad-secao">
              <div class="cad-secao-header"><v-icon size="14">mdi-filter-outline</v-icon> Aplicação</div>
              <div class="cad-secao-body">
                <v-row dense>
                  <v-col cols="12" md="6">
                    <v-select v-model="form.localEstoqueId"
                      :items="[{ id: null, nome: 'Todas as lojas' }, ...locais]"
                      item-title="nome" item-value="id"
                      label="Loja" variant="outlined" density="compact"
                      hint="Onde esta promoção vale" persistent-hint />
                  </v-col>
                  <v-col cols="12" md="6">
                    <v-select v-model="form.aplicaEm"
                      :items="[{title:'Todos os produtos',value:'Todos'},{title:'Categoria específica',value:'Categoria'},{title:'Marca específica',value:'Marca'},{title:'Produto específico',value:'Produto'}]"
                      label="Aplicar em" variant="outlined" density="compact"
                      @update:model-value="form.referenciaId = null" />
                  </v-col>
                  <v-col cols="12" md="6" v-if="form.aplicaEm !== 'Todos'">
                    <v-autocomplete v-model="form.referenciaId" :items="itensFiltro"
                      item-title="nome" item-value="id"
                      :label="'Selecionar ' + form.aplicaEm"
                      variant="outlined" density="compact" />
                  </v-col>
                  <v-col cols="12">
                    <div class="d-flex gap-4">
                      <v-switch v-model="form.apenasClube" label="Exclusivo para membros do Clube"
                        color="purple" density="compact" hide-details />
                      <v-switch v-if="form.tipo !== 'Sorteio'" v-model="form.cumulativo" label="Acumulável com outras promoções"
                        color="teal" density="compact" hide-details />
                    </div>
                  </v-col>
                </v-row>
              </div>
            </div>
          </div>
        </v-card-text>

        <v-card-actions class="pa-4">
          <v-spacer />
          <v-btn variant="text" @click="dialog = false">Cancelar</v-btn>
          <v-btn color="primary" size="large" rounded="lg" :loading="salvando" @click="salvar">Salvar</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Dialog Artes da Promoção -->
    <v-dialog v-model="dialogArtes" max-width="820" scrollable>
      <v-card rounded="xl">
        <v-card-title class="pa-4 d-flex align-center gap-2">
          <v-icon icon="mdi-image-multiple" color="purple" />
          Artes — {{ promocaoArtes?.nome }}
          <v-spacer />
          <v-btn icon="mdi-close" variant="text" density="compact" @click="dialogArtes = false" />
        </v-card-title>
        <v-divider />

        <v-card-text class="pa-4">
          <!-- Gerar artes -->
          <div v-if="!artesGeradas.length" class="text-center py-6">
            <v-icon icon="mdi-palette-outline" size="60" color="purple" class="mb-3" opacity="0.4" />
            <div class="text-body-1 font-weight-bold mb-1">Nenhuma arte gerada ainda</div>
            <div class="text-caption text-medium-emphasis mb-4">
              Gere automaticamente 3 layouts (Feed, Story e Banner) para esta promoção
            </div>
            <v-btn color="purple" size="large" prepend-icon="mdi-auto-fix"
              :loading="gerandoArtes" @click="gerarArtes">
              Gerar Artes Automaticamente
            </v-btn>
          </div>

          <template v-else>
            <!-- Abas por formato -->
            <v-tabs v-model="tabArte" density="compact" class="mb-4">
              <v-tab v-for="f in formatosArte" :key="f.id" :value="f.id">
                <v-icon :icon="f.icon" size="16" class="mr-1" />{{ f.label }}
              </v-tab>
            </v-tabs>

            <v-window v-model="tabArte">
              <v-window-item v-for="f in formatosArte" :key="f.id" :value="f.id">
                <div class="d-flex flex-column align-center gap-3">
                  <v-img v-if="urlArteFormato(f.id)" :src="urlArteFormato(f.id)"
                    :max-width="f.previewW" rounded="lg" class="border" />
                  <v-alert v-else type="info" variant="tonal" density="compact">
                    Este formato ainda não foi gerado. Clique em Regerar.
                  </v-alert>
                  <div class="d-flex gap-2">
                    <v-btn prepend-icon="mdi-download" color="purple" variant="tonal"
                      :disabled="!urlArteFormato(f.id)" @click="baixarArteUrl(f.id)">
                      Baixar PNG
                    </v-btn>
                    <v-btn prepend-icon="mdi-refresh" variant="text"
                      :loading="gerandoArtes" @click="gerarArtes">
                      Regerar
                    </v-btn>
                  </div>
                </div>
              </v-window-item>
            </v-window>

            <!-- Botão reagendar -->
            <v-divider class="my-4" />
            <div class="d-flex align-center gap-2">
              <v-icon icon="mdi-calendar-clock" color="primary" />
              <span class="text-body-2">Agendar publicação dessas artes</span>
              <v-spacer />
              <v-btn size="small" color="primary" variant="tonal"
                prepend-icon="mdi-send" @click="$router.push('/marketing')">
                Ir para Marketing
              </v-btn>
            </div>
          </template>
        </v-card-text>
      </v-card>
    </v-dialog>

    <!-- Dialog: sortear ganhador -->
    <v-dialog v-model="dialogSorteio" max-width="460">
      <v-card rounded="xl">
        <v-card-title class="pa-4 pb-2 d-flex align-center gap-2 text-body-1 font-weight-bold">
          <v-icon color="deep-purple">mdi-ticket-confirmation-outline</v-icon>
          Sortear — {{ sorteioSel?.nome }}
          <v-spacer />
          <v-btn icon="mdi-close" variant="text" density="compact" @click="dialogSorteio = false" />
        </v-card-title>
        <v-card-text class="pa-4 pt-2">
          <div class="d-flex align-center justify-space-between mb-3">
            <span class="text-body-2 text-medium-emphasis">Cupons registrados</span>
            <span class="text-h6 font-weight-bold">{{ totalCupons }}</span>
          </div>
          <v-switch v-model="apenasNaoSorteados" color="deep-purple" density="compact" hide-details
            label="Sortear só entre cupons ainda não sorteados" class="mb-2" />

          <v-alert v-if="ganhador" type="success" variant="tonal" class="mb-2">
            <div class="text-caption">🎉 Ganhador (cupom nº {{ String(ganhador.numero).padStart(5, '0') }})</div>
            <div class="text-h6 font-weight-bold">{{ ganhador.nomeCliente }}</div>
            <div class="text-body-2">📱 {{ ganhador.telefone || '—' }} · compra R$ {{ fmt(ganhador.valorCompra) }}</div>
          </v-alert>

          <div v-if="cupons.length" class="mt-2">
            <div class="text-caption text-medium-emphasis mb-1">Participantes</div>
            <div style="max-height:180px;overflow:auto">
              <v-table density="compact">
                <thead><tr><th style="width:56px">Nº</th><th>Nome</th><th>Telefone</th></tr></thead>
                <tbody>
                  <tr v-for="c in cupons" :key="c.id" :class="c.sorteado ? 'text-medium-emphasis' : ''">
                    <td>{{ String(c.numero).padStart(5, '0') }}</td>
                    <td>{{ c.nomeCliente }}<v-icon v-if="c.sorteado" size="12" class="ml-1" color="deep-purple" title="Já sorteado">mdi-check</v-icon></td>
                    <td>{{ c.telefone || '—' }}</td>
                  </tr>
                </tbody>
              </v-table>
            </div>
          </div>
          <div v-else class="text-center text-medium-emphasis pa-4">Nenhum cupom registrado ainda.</div>
        </v-card-text>
        <v-divider />
        <v-card-actions class="pa-3 justify-end">
          <v-btn variant="text" @click="dialogSorteio = false">Fechar</v-btn>
          <v-btn color="deep-purple" rounded="lg" prepend-icon="mdi-dice-multiple"
            :loading="sorteando" :disabled="!totalCupons" @click="sortear">Sortear ganhador</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted, watch } from 'vue'
import GuiaPassos from '@/components/GuiaPassos.vue'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'
import ArtePromoCanvas from './ArtePromoCanvas.vue'

const auth = useAuthStore()
const notif = useNotifStore()
// Atendente só visualiza promoções (e pode gerar artes); não cria/edita/exclui.
const ehAtendente = computed(() => auth.usuario?.role === 'Atendente')

const carregando = ref(false)
const salvando = ref(false)
const dialog = ref(false)
const editando = ref<string | null>(null)
const busca = ref('')
const filtroTipo = ref<string | null>(null)
const filtroStatus = ref<string | null>(null)
const promocoes = ref<any[]>([])
const itensFiltro = ref<any[]>([])

// Artes
const dialogArtes = ref(false)
const promocaoArtes = ref<any>(null)
const artesGeradas = ref<any[]>([])
const gerandoArtes = ref(false)
const tabArte = ref('FeedQuadrado')
const canvasRefs = ref<Record<string, any>>({})

const formatosArte = [
  { id: 'FeedQuadrado',     label: 'Feed',   icon: 'mdi-square',           previewW: 340 },
  { id: 'StoryVertical',    label: 'Story',  icon: 'mdi-cellphone',        previewW: 220 },
  { id: 'BannerHorizontal', label: 'Banner', icon: 'mdi-panorama-wide-angle', previewW: 520 },
]

const tiposPromocao = [
  { value: 'Desconto',             label: 'Desconto simples',        icon: 'mdi-tag',                   cor: 'error'       },
  { value: 'LeveXPagueY',          label: 'Leve X Pague Y',          icon: 'mdi-cart-arrow-right',      cor: 'orange'      },
  { value: 'DescontoProgressivo',  label: 'Desconto progressivo',    icon: 'mdi-chart-line',            cor: 'indigo'      },
  { value: 'Combo',                label: 'Combo / Kit',             icon: 'mdi-package-variant',       cor: 'teal'        },
  { value: 'Pix',                  label: 'Desconto Pix',            icon: 'mdi-qrcode',                cor: 'green'       },
  { value: 'Aniversariante',       label: 'Aniversariante',          icon: 'mdi-cake-variant-outline',  cor: 'pink'        },
  { value: 'Sorteio',              label: 'Sorteio (cupom)',         icon: 'mdi-ticket-confirmation-outline', cor: 'deep-purple' },
]

const locais = ref<any[]>([])

const formPadrao = () => ({
  nome: '', tipo: 'Desconto', tipoDesconto: 'Percentual', desconto: 0,
  dataInicio: new Date().toISOString().slice(0, 10), dataFim: '',
  aplicaEm: 'Todos', referenciaId: null as string | null,
  qtdeLeve: 3, qtdePague: 2, valorMinimoPedido: 0, limiteUso: 0,
  apenasClube: false, cumulativo: false,
  localEstoqueId: null as string | null, textoCupom: '',
})
const form = ref(formPadrao())

const headers = [
  { title: 'Promoção', key: 'nome' },
  { title: 'Desconto', key: 'desconto', width: 110 },
  { title: 'Período', key: 'periodo' },
  { title: 'Usos', key: 'qtdeUsada', width: 80 },
  { title: 'Status', key: 'status', width: 110 },
  { title: '', key: 'acoes', sortable: false, width: 260 },
]

const fmt = (v: number) => (v ?? 0).toLocaleString('pt-BR', { minimumFractionDigits: 2 })
const fmtData = (v: string) => v ? new Date(v).toLocaleDateString('pt-BR') : '—'
const labelTipo = (t: string) => tiposPromocao.find(x => x.value === t)?.label ?? t
const corTipo = (t: string) => tiposPromocao.find(x => x.value === t)?.cor ?? 'default'
const corStatus = (s: string) => s === 'Ativa' ? 'success' : s === 'Agendada' ? 'info' : 'default'

async function carregar() {
  carregando.value = true
  try {
    const r = await api.get('/promocoes', {
      params: { empresaId: auth.empresaId, tipo: filtroTipo.value, status: filtroStatus.value, q: busca.value }
    })
    promocoes.value = r.data ?? []
  } catch { promocoes.value = [] }
  finally { carregando.value = false }
}

// Carrega as opções do autocomplete conforme "Aplicar em" (produto/categoria/marca).
async function carregarItensFiltro() {
  const tipo = form.value.aplicaEm
  if (tipo === 'Todos') { itensFiltro.value = []; return }
  try {
    if (tipo === 'Produto') {
      const r = await api.get('/produtos', { params: { empresaId: auth.empresaId, pagina: 1, tamanhoPagina: 1000 } })
      const itens: any[] = r.data?.itens ?? r.data ?? []
      itensFiltro.value = itens.map(p => ({ id: p.id, nome: p.descricao }))
    } else if (tipo === 'Categoria') {
      const r = await api.get('/categorias', { params: { empresaId: auth.empresaId } })
      itensFiltro.value = (r.data ?? []).map((c: any) => ({ id: c.id, nome: c.nome }))
    } else if (tipo === 'Marca') {
      const r = await api.get('/marcas', { params: { empresaId: auth.empresaId } })
      itensFiltro.value = (r.data ?? []).map((m: any) => ({ id: m.id, nome: m.nome }))
    }
  } catch { itensFiltro.value = [] }
}

// Recarrega as opções sempre que o tipo de aplicação muda (inclui abertura de edição).
watch(() => form.value.aplicaEm, () => { carregarItensFiltro() })

function abrirNova() {
  editando.value = null
  form.value = formPadrao()
  dialog.value = true
}

function editar(item: any) {
  editando.value = item.id
  form.value = {
    ...formPadrao(),
    ...item,
    // As datas vêm como ISO do backend; o input type=date espera yyyy-MM-dd
    dataInicio: item.dataInicio ? String(item.dataInicio).slice(0, 10) : '',
    dataFim: item.dataFim ? String(item.dataFim).slice(0, 10) : '',
  }
  dialog.value = true
}

async function salvar() {
  if (!form.value.nome) { notif.erro('Nome é obrigatório.'); return }
  salvando.value = true
  try {
    if (editando.value) {
      await api.put(`/promocoes/${editando.value}`, form.value)
      notif.ok('Promoção atualizada!')
    } else {
      await api.post('/promocoes', { ...form.value, empresaId: auth.empresaId })
      notif.ok('Promoção salva! Abra o ícone 🎨 para gerar as artes com IA.')
    }
    dialog.value = false
    await carregar()
  } catch { notif.erro('Erro ao salvar promoção.') }
  finally { salvando.value = false }
}

function abrirArtes(item: any) {
  promocaoArtes.value = item
  artesGeradas.value = []
  tabArte.value = 'FeedQuadrado'
  dialogArtes.value = true
  // Carrega artes já existentes do backend
  carregarArtesDaPromocao(item)
}

async function carregarArtesDaPromocao(item: any) {
  try {
    const r = await api.get('/marketing/artes', { params: { empresaId: auth.empresaId } })
    const nome = item.nome
    // Só conta artes com imagem gerada (ignora registros órfãos sem PNG),
    // senão o botão de gerar fica escondido e o dialog mostra imagens quebradas.
    artesGeradas.value = (r.data ?? []).filter((a: any) =>
      a.titulo?.startsWith(nome + ' — ') && a.urlExportada)
  } catch { artesGeradas.value = [] }
}

async function gerarArtes() {
  if (!promocaoArtes.value) return
  const p = promocaoArtes.value
  gerandoArtes.value = true
  try {
    await api.post('/marketing/artes/auto-promocao', {
      empresaId: auth.empresaId,
      nomePromocao: p.nome,
      desconto: p.desconto,
      tipoDesconto: p.tipoDesconto,
      tipoPromocao: p.tipo,
      aplicaEm: p.aplicaEm,
      dataInicio: p.dataInicio,
      dataFim: p.dataFim || null,
      apenasClube: p.apenasClube ?? false,
      // Foto do produto entra na arte quando a promoção é de um produto específico.
      produtoId: p.aplicaEm === 'Produto' ? p.referenciaId : null,
    }, { timeout: 180000 }) // geração de 3 imagens na IA pode levar ~40s
    await carregarArtesDaPromocao(p)
    notif.ok('Artes geradas com IA (logo, cores e foto da marca)!')
  } catch (e: any) {
    notif.erro(e?.response?.data?.mensagem ?? 'Erro ao gerar artes.')
  } finally { gerandoArtes.value = false }
}

// URL da imagem gerada para um formato (via endpoint /exportar, anônimo).
function urlArteFormato(formatoId: string) {
  const arte = artesGeradas.value.find((a: any) => a.formato === formatoId)
  return arte ? `/api/marketing/artes/${arte.id}/exportar?t=${Date.parse(arte.criadoEm) || Date.now()}` : ''
}
function baixarArteUrl(formatoId: string) {
  const arte = artesGeradas.value.find((a: any) => a.formato === formatoId)
  if (arte) window.open(`/api/marketing/artes/${arte.id}/exportar?download=1`, '_blank')
}

function layoutParaFormato(formato: string) {
  const p = promocaoArtes.value
  if (!p) return {}
  return {
    gerador: 'AutoPromocao',
    formato,
    nomePromocao: p.nome,
    desconto: p.desconto,
    tipoDesconto: p.tipoDesconto,
    tipoPromocao: p.tipo,
    aplicaEm: p.aplicaEm,
    dataInicio: p.dataInicio,
    dataFim: p.dataFim,
    apenasClube: p.apenasClube ?? false,
  }
}

async function baixarArte(formato: string) {
  const ref = canvasRefs.value[formato]
  if (ref?.exportarPng) await ref.exportarPng()
}

async function alternarStatus(item: any) {
  try {
    const novoStatus = item.status === 'Ativa' ? 'Encerrada' : 'Ativa'
    await api.patch(`/promocoes/${item.id}/status`, { status: novoStatus })
    await carregar()
  } catch { notif.erro('Erro ao alterar status.') }
}

async function excluir(id: string) {
  try {
    await api.delete(`/promocoes/${id}`)
    await carregar()
    notif.ok('Promoção removida.')
  } catch { notif.erro('Erro ao remover.') }
}

async function carregarLocais() {
  try {
    const r = await api.get('/locais-estoque', { params: { empresaId: auth.empresaId } })
    locais.value = r.data ?? []
  } catch { locais.value = [] }
}
const nomeLoja = (id: string | null) => id ? (locais.value.find(l => l.id === id)?.nome ?? '—') : 'Todas as lojas'

// ── Sortear ganhador ──────────────────────────────────────────────
const dialogSorteio = ref(false)
const sorteioSel = ref<any>(null)
const cupons = ref<any[]>([])
const ganhador = ref<any>(null)
const sorteando = ref(false)
const apenasNaoSorteados = ref(true)
const totalCupons = computed(() => cupons.value.length)

async function abrirSorteio(item: any) {
  sorteioSel.value = item
  ganhador.value = null
  apenasNaoSorteados.value = true
  cupons.value = []
  dialogSorteio.value = true
  await carregarCupons()
}
async function carregarCupons() {
  try {
    const r = await api.get('/cupons-sorteio', {
      params: { empresaId: auth.empresaId, promocaoId: sorteioSel.value.id },
    })
    cupons.value = r.data ?? []
  } catch { cupons.value = [] }
}
async function sortear() {
  if (!sorteioSel.value) return
  sorteando.value = true
  try {
    const r = await api.post('/cupons-sorteio/sortear', {
      empresaId: auth.empresaId,
      promocaoId: sorteioSel.value.id,
      apenasNaoSorteados: apenasNaoSorteados.value,
    })
    ganhador.value = r.data
    notif.ok(`🎉 Ganhador: ${r.data.nomeCliente} (cupom nº ${r.data.numero})`)
    await carregarCupons()
  } catch (e: any) {
    notif.erro(e?.response?.data?.mensagem ?? 'Nenhum cupom disponível para sorteio.')
  } finally { sorteando.value = false }
}

onMounted(() => { carregar(); carregarLocais() })
</script>

<style scoped>
.cursor-pointer { cursor: pointer; }
.cad-header { display:flex; align-items:center; justify-content:space-between; padding:16px 20px; }
.cad-body { background:#f5f6f8; padding:16px; display:flex; flex-direction:column; gap:12px; }
.cad-secao { background:white; border-radius:12px; border:1px solid #e8edf3; overflow:hidden; }
.cad-secao-header { display:flex; align-items:center; gap:6px; padding:10px 16px; background:#f8f9fb; border-bottom:1px solid #e8edf3; font-size:0.75rem; font-weight:700; text-transform:uppercase; letter-spacing:0.07em; color:rgb(var(--v-theme-primary)); }
.cad-secao-body { padding:16px; }
</style>
