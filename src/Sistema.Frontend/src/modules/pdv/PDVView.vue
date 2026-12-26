<template>
  <div class="pdv-shell">

    <!-- ══ BARRA SUPERIOR ══════════════════════════════════════════ -->
    <div class="pdv-topbar">
      <div class="pdv-topbar-left">
        <v-btn v-if="mobile" icon="mdi-menu" variant="text" size="small" color="white"
          class="pdv-menu-btn" title="Menu" @click="ui.alternarMenu()" />
        <div class="pdv-brand">
          <v-icon icon="mdi-point-of-sale" size="20" color="rgba(255,255,255,.7)" />
          <span class="pdv-brand-name">PDV</span>
        </div>
        <v-chip v-if="sessaoAtual" size="x-small" color="success" variant="flat">
          <v-icon start size="10">mdi-circle</v-icon>
          Caixa #{{ sessaoAtual.numero }}
        </v-chip>
        <v-chip v-else-if="verificandoCaixa" size="x-small" color="warning" variant="flat">
          Verificando...
        </v-chip>
        <v-chip v-else size="x-small" color="error" variant="flat"
          style="cursor:pointer" @click="dialogAbrirCaixa = true">
          Sem caixa aberto
        </v-chip>
      </div>
      <div class="pdv-topbar-center">
        <v-text-field
          ref="inputCodigo"
          v-model="codigoDigitado"
          placeholder="Código de barras, SKU ou nome do produto"
          prepend-inner-icon="mdi-barcode-scan"
          variant="outlined"
          density="compact"
          hide-details
          autofocus
          rounded="lg"
          class="pdv-search"
          enterkeyhint="search"
          inputmode="search"
          @keyup.enter="buscarProduto"
        >
          <template #append-inner>
            <v-btn icon size="small" variant="text" color="rgba(255,255,255,.75)"
              title="Buscar produto" @click="buscarProduto">
              <v-icon size="22">mdi-magnify</v-icon>
            </v-btn>
            <v-btn icon size="small" variant="text" color="rgba(255,255,255,.75)"
              title="Escanear com câmera" @click="abrirScanner">
              <v-icon size="22">mdi-camera</v-icon>
            </v-btn>
          </template>
        </v-text-field>
      </div>
      <div class="pdv-topbar-right">
        <div class="pdv-info-pill">
          <v-icon size="13">mdi-account-outline</v-icon>
          {{ nomeOperador }}
        </div>
        <div class="pdv-info-pill">
          <v-icon size="13">mdi-clock-outline</v-icon>
          {{ horaAtual }}
        </div>
        <v-btn icon="mdi-pause-circle-outline" size="small" variant="text" color="rgba(255,255,255,.75)"
          :disabled="!itens.length" title="Colocar venda em espera (Ctrl+E)" @click="suspenderVenda" />
        <v-btn size="small" variant="text" color="rgba(255,255,255,.75)"
          title="Vendas em espera (Ctrl+L)" @click="dialogEspera = true">
          <v-badge :content="vendasEmEspera.length" :model-value="vendasEmEspera.length > 0" color="warning">
            <v-icon>mdi-play-circle-outline</v-icon>
          </v-badge>
        </v-btn>
        <v-btn icon="mdi-printer-outline" size="small" variant="text" color="rgba(255,255,255,.75)"
          :disabled="!ultimaVendaId" title="Reimprimir último cupom (Ctrl+P)" @click="reimprimirUltimo" />
        <v-btn icon="mdi-cash-register" size="small" variant="text" color="rgba(255,255,255,.75)"
          :disabled="!sessaoAtual" title="Sangria / Reforço de caixa (Ctrl+M)" @click="abrirCaixaMov" />
        <v-btn v-if="!mobile" :icon="emTelaCheia ? 'mdi-fullscreen-exit' : 'mdi-fullscreen'"
          size="small" variant="text" color="rgba(255,255,255,.6)"
          :title="emTelaCheia ? 'Sair da tela cheia' : 'Tela cheia'" @click="alternarTelaCheia" />
        <v-btn icon="mdi-keyboard-outline" size="small" variant="text"
          color="rgba(255,255,255,.5)" @click="modalAtalhos = true" title="Atalhos (F1)" />
      </div>
    </div>

    <!-- ══ CORPO PRINCIPAL ══════════════════════════════════════════ -->
    <div class="pdv-body">

      <!-- ── COLUNA ESQUERDA: Itens ─────────────────────────── -->
      <div class="pdv-col-itens">

        <!-- Faixa fixa do SORTEIO (lembrete sempre visível + progresso ao vivo) -->
        <div v-for="s in sorteios" :key="s.id" class="pdv-sorteio-bar"
          :class="{ 'pdv-sorteio-bar--ok': total > 0 && total >= s.valorMinimoPedido }">
          <v-icon size="20" class="mr-2">mdi-ticket-confirmation-outline</v-icon>
          <span>
            <strong>SORTEIO:</strong>{{ ' ' }}
            <template v-if="s.cumulativo">cada <strong>R$ {{ fmt(s.valorMinimoPedido) }}</strong> na mesma compra dá 1 número da sorte para{{ ' ' }}</template>
            <template v-else>compras a partir de <strong>R$ {{ fmt(s.valorMinimoPedido) }}</strong> concorrem a{{ ' ' }}</template>
            <strong>{{ s.nome }}</strong>.
            <template v-if="total > 0 && total < s.valorMinimoPedido">
              Faltam <strong>R$ {{ fmt(s.valorMinimoPedido - total) }}</strong> para o cliente concorrer — ofereça mais um item!
            </template>
            <template v-else-if="total > 0 && total >= s.valorMinimoPedido">
              ✅ Cliente <strong>JÁ concorre<template v-if="s.cumulativo"> com {{ textoNumeros(numerosDaSorte(s, total)) }}</template></strong> — os números saem ao finalizar!
              <template v-if="s.cumulativo">Faltam <strong>R$ {{ fmt((numerosDaSorte(s, total) + 1) * s.valorMinimoPedido - total) }}</strong> para mais 1.</template>
            </template>
            <template v-else>
              Ofereça o cupom ao cliente!
            </template>
          </span>
        </div>

        <!-- Faixa de promoções ativas (banner rotativo automático) -->
        <transition name="pdv-promo-slide">
          <div v-if="promoAtiva && !promoDismissed" class="pdv-promo-bar">
            <v-icon size="20" class="pdv-promo-icon">mdi-bullhorn-variant</v-icon>
            <div class="pdv-promo-viewport" style="cursor:pointer" title="Ver todas as ofertas"
              @click="dialogOfertas = true">
              <transition name="pdv-promo-fade" mode="out-in">
                <span class="pdv-promo-texto" :key="promoIdx">
                  <strong>Informe ao cliente:</strong> {{ promoAtiva }}
                </span>
              </transition>
            </div>
            <button v-if="todasPromocoes.length > 1" class="pdv-promo-vertodas"
              title="Ver todas as ofertas" @click="dialogOfertas = true">
              Ver todas ({{ todasPromocoes.length }})
            </button>
            <button class="pdv-promo-dismiss" title="Dispensar" @click="fecharPromo">
              <v-icon size="14">mdi-close</v-icon>
            </button>
          </div>
        </transition>

        <!-- Cabeçalho das colunas -->
        <div class="pdv-col-header">
          <span class="pdv-ch-seq">#</span>
          <span class="pdv-ch-info">Produto</span>
          <span class="pdv-ch-qtd">Quantidade</span>
          <span class="pdv-ch-tot">Total</span>
          <span class="pdv-ch-del"></span>
        </div>

        <!-- Lista de itens -->
        <div class="pdv-itens-wrap">
          <!-- Estado vazio -->
          <transition name="fade">
            <div v-if="!itens.length" class="pdv-vazio">
              <div class="pdv-vazio-icon">
                <v-icon icon="mdi-barcode-scan" size="44" color="#94a3b8" />
              </div>
              <div class="pdv-vazio-titulo">Aguardando produto</div>
              <div class="pdv-vazio-sub">Digite o código ou escaneie o código de barras</div>
              <div class="pdv-hint-chips">
                <div class="pdv-hint-chip"><kbd>F1</kbd> Ajuda</div>
                <div class="pdv-hint-chip"><kbd>F10</kbd> Finalizar</div>
                <div class="pdv-hint-chip"><kbd>ESC</kbd> Cancelar</div>
              </div>
            </div>
          </transition>

          <!-- Itens da venda -->
          <div v-if="itens.length" class="pdv-itens-lista">
            <transition-group name="slide-item">
              <div
                v-for="(item, i) in itens"
                :key="item.produtoId + i"
                class="pdv-item"
                :class="{ 'pdv-item--selected': itemSelecionado === i }"
                @click="itemSelecionado = i"
              >
                <!-- Número sequencial -->
                <div class="pdv-item-seq">{{ i + 1 }}</div>

                <!-- Info do produto -->
                <div class="pdv-item-info">
                  <div class="pdv-item-nome">{{ item.descricao }}</div>
                  <div class="pdv-item-detalhe">
                    <span>{{ item.codigo }}</span>
                    <span class="sep">·</span>
                    <span>{{ item.unidade }}</span>
                    <span class="sep">·</span>
                    <span>R$ {{ fmt(item.precoUnitario) }}</span>
                    <span v-if="item.desconto > 0" style="color:#fbbf24;margin-left:4px">
                      − R$ {{ fmt(item.desconto) }}
                    </span>
                    <span v-if="i === promoItemIndex && descontoPromo > 0"
                      style="color:#10b981;margin-left:4px;font-weight:600">
                      🎁 −R$ {{ fmt(descontoPromo) }} (promo {{ promoMenorValor?.desconto }}%)
                    </span>
                  </div>
                </div>

                <!-- Qtd inline -->
                <div class="pdv-item-qtd">
                  <button class="pdv-qtd-btn" @click.stop="ajustarQtd(i, -1)">−</button>
                  <input
                    v-model.number="item.quantidade"
                    class="pdv-qtd-input"
                    type="number"
                    :min="item.porPeso ? 0.001 : 1"
                    :step="item.porPeso ? 0.1 : 1"
                    :title="item.porPeso ? 'Quantidade em KG' : ''"
                    @change="recalcular(i)"
                    @click.stop
                  />
                  <button class="pdv-qtd-btn" @click.stop="ajustarQtd(i, 1)">+</button>
                </div>

                <!-- Total do item -->
                <div class="pdv-item-total">R$ {{ fmt(item.total) }}</div>

                <!-- Desconto no item -->
                <button
                  class="pdv-item-desc"
                  :class="{ ativo: item.desconto > 0 }"
                  title="Desconto neste item"
                  @click.stop="abrirDescontoItem(i)"
                >
                  <v-icon size="16">mdi-tag-minus-outline</v-icon>
                </button>

                <!-- Remover -->
                <button class="pdv-item-del" title="Remover (Delete)" @click.stop="removerItem(i)">
                  <v-icon size="16">mdi-close</v-icon>
                </button>
              </div>
            </transition-group>
          </div>
        </div>

        <!-- Rodapé com totais -->
        <div class="pdv-totais">
          <div class="pdv-totais-linha">
            <span>{{ totalItens }} {{ totalItens === 1 ? 'item' : 'itens' }}</span>
            <span>Subtotal: R$ {{ fmt(subtotal) }}</span>
          </div>
          <div v-if="desconto > 0" class="pdv-totais-linha" style="color:#f59e0b">
            <span>Desconto aplicado</span>
            <span>− R$ {{ fmt(desconto) }}</span>
          </div>
          <div v-if="descontoPromo > 0" class="pdv-totais-linha" style="color:#10b981">
            <span>🎁 Promoção · menor valor {{ promoMenorValor?.desconto }}%</span>
            <span>− R$ {{ fmt(descontoPromo) }}</span>
          </div>
          <div v-if="cashbackAplicado > 0" class="pdv-totais-linha" style="color:#10b981">
            <span><v-icon size="14" class="mr-1">mdi-wallet-giftcard</v-icon>Cashback usado</span>
            <span>− R$ {{ fmt(cashbackAplicado) }}</span>
          </div>
          <div v-if="ehEntrega && taxaEntrega > 0" class="pdv-totais-linha" style="color:#2563eb">
            <span><v-icon size="14" class="mr-1">mdi-moped</v-icon>Taxa de entrega</span>
            <span>+ R$ {{ fmt(taxaEntrega) }}</span>
          </div>
          <div class="pdv-totais-total">
            <span class="pdv-total-label">Total a pagar</span>
            <span class="pdv-total-valor">R$ {{ fmt(valorAReceber) }}</span>
          </div>
          <div v-if="ehEntrega && taxaEntrega > 0" class="pdv-totais-linha" style="font-size:11px;color:#94a3b8">
            <span>produtos (cupom)</span>
            <span>R$ {{ fmt(total) }}</span>
          </div>
        </div>
      </div>

      <!-- ── COLUNA DIREITA: Pagamento ──────────────────────── -->
      <div class="pdv-col-pag">

        <!-- Cliente / CPF -->
        <div class="pdv-pag-section">
          <div class="pdv-pag-label">
            <v-icon size="14" class="mr-1">mdi-account-outline</v-icon>
            Cliente <kbd class="pdv-kbd">F3</kbd>
          </div>
          <v-autocomplete
            ref="inputCliente"
            v-model="clienteId"
            v-model:search="buscaCliente"
            :items="clientes"
            item-title="nome"
            item-value="id"
            variant="outlined"
            density="compact"
            hide-details
            clearable
            no-filter
            placeholder="Nome, CPF ou telefone..."
            class="mb-2"
            :loading="buscandoCliente"
            @update:search="pesquisarCliente"
            @keydown.tab="selecionarPrimeiroCliente"
            @keydown.enter="selecionarPrimeiroCliente"
          >
            <template #item="{ props, item }">
              <v-list-item v-bind="props" :title="item.raw.nome" prepend-icon="mdi-account-outline"
                :subtitle="clienteSubtitulo(item.raw)" />
            </template>
            <template #no-data>
              <v-list-item v-if="buscaCliente && buscaCliente.trim().length >= 2"
                :title="'Cadastrar cliente: ' + buscaCliente.trim()"
                prepend-icon="mdi-account-plus-outline"
                @click="cadastrarClienteRapido(buscaCliente.trim())" />
              <v-list-item v-else title="Digite nome, CPF ou telefone para buscar ou cadastrar" disabled />
            </template>
          </v-autocomplete>
          <div class="d-flex align-center ga-2">
            <v-btn-toggle v-model="tipoDocConsumidor" density="compact" mandatory variant="outlined" rounded="lg">
              <v-btn value="cpf" size="small">CPF</v-btn>
              <v-btn value="cnpj" size="small">CNPJ</v-btn>
            </v-btn-toggle>
            <v-text-field
              ref="inputCpf"
              v-model="cpfConsumidor"
              :placeholder="tipoDocConsumidor === 'cpf' ? '000.000.000-00' : '00.000.000/0000-00'"
              variant="outlined"
              density="compact"
              hide-details
              clearable
              :maxlength="tipoDocConsumidor === 'cpf' ? 14 : 18"
              class="flex-grow-1"
              @input="onInputDoc"
            />
          </div>
        </div>

        <!-- Entrega (tele-entrega) — botão de destaque -->
        <div class="pdv-pag-section">
          <button class="pdv-entrega-btn" :class="{ 'pdv-entrega-btn--on': ehEntrega }"
            @click="ehEntrega = !ehEntrega">
            <v-icon :icon="ehEntrega ? 'mdi-moped' : 'mdi-moped-outline'" size="26" />
            <div class="pdv-entrega-btn-txt">
              <span class="pdv-entrega-btn-titulo">{{ ehEntrega ? 'ENTREGA ATIVA' : 'ENTREGA' }}</span>
              <span class="pdv-entrega-btn-sub">{{ ehEntrega ? 'pedido de tele-entrega' : 'clique se for entrega' }}</span>
            </div>
            <v-icon size="22">{{ ehEntrega ? 'mdi-check-circle' : 'mdi-plus-circle-outline' }}</v-icon>
          </button>
          <v-expand-transition>
            <div v-if="ehEntrega" class="pdv-entrega-box">
              <v-text-field v-model="entregaNome" placeholder="Nome do cliente"
                variant="outlined" density="compact" hide-details class="mb-2" prepend-inner-icon="mdi-account-outline" />
              <v-text-field v-model="entregaTelefone" placeholder="Telefone / WhatsApp"
                variant="outlined" density="compact" hide-details class="mb-2" prepend-inner-icon="mdi-phone-outline" />
              <v-text-field v-model="entregaCep" placeholder="CEP (digite e buscar)"
                variant="outlined" density="compact" hide-details class="mb-2" maxlength="9"
                prepend-inner-icon="mdi-map-search-outline" :loading="buscandoCep"
                @keyup.enter="buscarCep" @blur="buscarCep">
                <template #append-inner>
                  <v-btn size="small" variant="text" color="primary" :loading="buscandoCep" @click="buscarCep">Buscar</v-btn>
                </template>
              </v-text-field>
              <v-textarea ref="inputEndereco" v-model="entregaEndereco" placeholder="Endereço de entrega (rua, nº, bairro, referência)"
                variant="outlined" density="compact" hide-details rows="2" auto-grow class="mb-2" prepend-inner-icon="mdi-map-marker-outline" />
              <v-text-field v-model.number="taxaEntrega" label="Taxa de entrega" type="number" min="0" prefix="R$"
                variant="outlined" density="compact" hide-details
                hint="Não entra no cupom fiscal — só no romaneio" persistent-hint />
              <v-btn v-if="redePix" block color="teal" class="mt-3 text-none pdv-cobrar-btn" rounded="lg"
                :loading="gerandoPix" :disabled="!itens.length || valorAReceber <= 0" @click="cobrarPixEntrega">
                <v-icon start size="20">mdi-qrcode</v-icon>Cobrar por Pix
              </v-btn>
              <v-btn v-if="redeCartao" block color="indigo" class="mt-2 text-none pdv-cobrar-btn" rounded="lg"
                :loading="gerandoCartao" :disabled="!itens.length || valorAReceber <= 0" @click="cobrarCartaoEntrega">
                <v-icon start size="20">mdi-credit-card-outline</v-icon>Cobrar por Cartão
              </v-btn>
              <v-btn v-if="!redeCartao" block color="indigo" class="mt-3 text-none pdv-cobrar-btn" rounded="lg"
                :disabled="!itens.length || valorAReceber <= 0" @click="abrirLinkManual">
                <v-icon start size="20">mdi-link-variant</v-icon>Link de pagamento (Rede)
              </v-btn>
            </div>
          </v-expand-transition>
        </div>

        <!-- Cashback do Clube -->
        <div v-if="cashbackInfo && cashbackInfo.saldo > 0" class="pdv-pag-section">
          <div class="pdv-cashback-box" :class="{ 'pdv-cashback-box--on': usarCashback && cashbackAplicado > 0 }">
            <div class="d-flex align-center justify-space-between">
              <div class="d-flex align-center ga-2">
                <v-icon size="18" color="#10b981">mdi-wallet-giftcard</v-icon>
                <div>
                  <div class="pdv-cashback-titulo">{{ cashbackInfo.nomeClube || 'Cashback' }}</div>
                  <div class="pdv-cashback-saldo">Saldo: <b>R$ {{ fmt(cashbackInfo.saldo) }}</b></div>
                </div>
              </div>
              <v-switch
                v-model="usarCashback"
                :disabled="!cashbackInfo.podeResgatar || cashbackMax <= 0"
                color="#10b981"
                density="compact"
                hide-details
                inset
              />
            </div>
            <div v-if="!cashbackInfo.podeResgatar" class="pdv-cashback-hint">
              Mínimo de R$ {{ fmt(cashbackInfo.minimoResgate) }} para resgatar.
            </div>
            <div v-else-if="usarCashback && cashbackAplicado > 0" class="pdv-cashback-hint pdv-cashback-hint--ok">
              Aplicando <b>R$ {{ fmt(cashbackAplicado) }}</b> nesta compra
              <span v-if="cashbackInfo.limiteUsoPercent < 100"> (limite {{ fmt(cashbackInfo.limiteUsoPercent) }}% do total)</span>.
            </div>
            <div v-else-if="usarCashback" class="pdv-cashback-hint">
              Adicione itens para aplicar o cashback.
            </div>
          </div>
        </div>

        <!-- Desconto -->
        <div class="pdv-pag-section">
          <div class="pdv-pag-label">
            <v-icon size="14" class="mr-1">mdi-tag-outline</v-icon>
            Desconto <kbd class="pdv-kbd">F2</kbd>
          </div>
          <div class="d-flex ga-2">
            <v-text-field
              ref="inputDesconto"
              v-model.number="descontoReais"
              prefix="R$"
              type="number"
              variant="outlined"
              density="compact"
              hide-details
              placeholder="0,00"
              @update:model-value="sincrDesconto('reais')"
            />
            <v-text-field
              v-model.number="descontoPct"
              suffix="%"
              type="number"
              variant="outlined"
              density="compact"
              hide-details
              placeholder="0"
              style="max-width:100px"
              @update:model-value="sincrDesconto('pct')"
            />
          </div>
        </div>

        <!-- Formas de pagamento -->
        <div class="pdv-pag-section">
          <div class="pdv-pag-label">
            <v-icon size="14" class="mr-1">mdi-cash-multiple</v-icon>
            Pagamento
          </div>
          <div class="pdv-fps-grid">
            <button
              v-for="fp in formasPagamento"
              :key="fp.tipo"
              class="pdv-fp-btn"
              :class="{ 'pdv-fp-btn--ativo': pagamentos.some(p => p.tipo === fp.tipo) }"
              :style="{ '--fp-cor': fp.cor }"
              @click="selecionarFormaPagamento(fp.tipo)"
            >
              <v-icon :icon="fp.icon" size="20" :color="fp.cor" />
              <span>{{ fp.label }}</span>
              <kbd v-if="fp.key" class="pdv-kbd-fp">{{ fp.key }}</kbd>
            </button>
          </div>

          <!-- Valores por forma -->
          <div v-if="pagamentos.length" class="mt-3">
            <div v-for="(pag, i) in pagamentos" :key="i" class="d-flex align-center ga-2 mb-2">
              <div class="pdv-pag-forma-label">
                <v-icon :icon="formasPagamento.find(f => f.tipo === pag.tipo)?.icon" size="16" class="mr-1" />
                {{ pag.tipo }}
                <span v-if="pag.operadoraNome" class="text-caption text-medium-emphasis">
                  · {{ pag.operadoraNome }}<span v-if="(pag.parcelas ?? 1) > 1"> {{ pag.parcelas }}x</span>
                </span>
                <span v-else-if="pag.crediarioParcelas" class="text-caption text-medium-emphasis">
                  · {{ pag.crediarioParcelas }}x<span v-if="(pag.crediarioEntrada ?? 0) > 0"> (entrada R$ {{ fmt(pag.crediarioEntrada) }})</span>
                </span>
              </div>
              <v-text-field
                v-model.number="pag.valor"
                prefix="R$"
                type="number"
                variant="outlined"
                density="compact"
                hide-details
                class="flex-grow-1"
              />
              <button class="pdv-del-pag" @click="pagamentos.splice(i, 1)">
                <v-icon size="16">mdi-close</v-icon>
              </button>
            </div>

            <!-- Botão dinheiro exato -->
            <v-btn v-if="pagamentos.some(p => p.tipo === 'Dinheiro')"
              size="small" variant="tonal" color="success" block class="mt-1"
              prepend-icon="mdi-cash-check"
              @click="dinheiroExato">
              Dinheiro Exato <kbd class="ml-2 pdv-kbd">F5</kbd>
            </v-btn>
          </div>
        </div>

        <!-- Status do pagamento -->
        <div class="pdv-pag-status" :class="statusPagamentoClass">
          <div v-if="!pagamentos.length" class="pdv-status-hint">
            Selecione a forma de pagamento
          </div>
          <template v-else>
            <div v-if="troco > 0" class="pdv-status-troco">
              <v-icon icon="mdi-cash-refund" size="18" class="mr-1" />
              Troco: <strong>R$ {{ fmt(troco) }}</strong>
            </div>
            <div v-else-if="totalPago >= valorAReceber && valorAReceber > 0" class="pdv-status-ok">
              <v-icon icon="mdi-check-circle-outline" size="18" class="mr-1" />
              Pagamento confirmado
            </div>
            <div v-else-if="totalPago > 0 && totalPago < valorAReceber" class="pdv-status-falta">
              <v-icon icon="mdi-alert-circle-outline" size="18" class="mr-1" />
              Faltam: <strong>R$ {{ fmt(valorAReceber - totalPago) }}</strong>
            </div>
          </template>
        </div>

        <!-- Separador -->
        <div class="pdv-sep"></div>

        <!-- Colaborador -->
        <div class="pdv-pag-section">
          <div class="pdv-pag-label">
            <v-icon size="14" class="mr-1">mdi-account-tie-outline</v-icon>
            Colaborador
          </div>
          <v-select
            v-model="colaboradorId"
            :items="vendedoresDaLoja"
            item-title="nome"
            item-value="id"
            variant="outlined"
            density="compact"
            hide-details
          />
        </div>

        <!-- Botões de ação -->
        <div class="pdv-acoes">
          <button
            class="pdv-btn-finalizar"
            :class="{ 'pdv-btn-finalizar--ok': podeFinalizarVenda }"
            :disabled="!podeFinalizarVenda || finalizando"
            @click="finalizar"
          >
            <v-icon icon="mdi-check-circle" size="24" class="mr-2" />
            <span>{{ finalizando ? 'Finalizando...' : 'Finalizar Venda' }}</span>
            <kbd class="pdv-kbd-big">F10</kbd>
          </button>

          <button class="pdv-btn-cancelar" :disabled="!itens.length" @click="cancelar">
            <v-icon icon="mdi-close-circle-outline" size="18" class="mr-1" />
            Cancelar Venda
            <kbd class="pdv-kbd">ESC</kbd>
          </button>
        </div>

      </div>
    </div>

    <!-- ══ DIALOG SCANNER CÂMERA ══════════════════════════════════ -->
    <!-- Dialog: pagamento com cartão (operadora + parcelas + taxa) -->
    <v-dialog v-model="dialogCartao" max-width="440">
      <v-card rounded="xl">
        <v-card-title class="pa-4 pb-2 d-flex align-center gap-2 text-body-1 font-weight-bold">
          <v-icon color="primary">mdi-credit-card-outline</v-icon>
          Cartão de {{ cartaoTipo }}
        </v-card-title>
        <v-card-text class="pa-4 pt-2">
          <div class="text-body-2 font-weight-medium mb-2">Bandeira do cartão</div>
          <div v-if="opcoesCartao.length" class="d-flex flex-wrap gap-2 mb-2">
            <v-chip v-for="op in opcoesCartao" :key="op.label" size="large" label
              :color="cartaoBandeiraSel?.label === op.label ? 'primary' : undefined"
              :variant="cartaoBandeiraSel?.label === op.label ? 'flat' : 'outlined'"
              @click="cartaoBandeiraSel = op">
              {{ op.label }}
            </v-chip>
          </div>
          <v-alert v-else type="warning" variant="tonal" density="compact" class="mb-2">
            Nenhuma bandeira/maquininha cadastrada em Financeiro → Operadoras de Cartão.
          </v-alert>

          <v-select v-if="cartaoTipo === 'Crédito'" v-model.number="cartaoParcelas"
            :items="[1,2,3,4,5,6,7,8,9,10,11,12]" label="Parcelas"
            variant="outlined" density="compact" hide-details class="mt-1">
            <template #selection="{ item }">{{ item.value }}x</template>
            <template #item="{ item, props }">
              <v-list-item v-bind="props" :title="`${item.value}x`" />
            </template>
          </v-select>

          <v-alert type="info" variant="tonal" density="compact" class="mt-3">
            <div class="d-flex justify-space-between">
              <span>Valor a cobrar</span><b>R$ {{ fmt(cartaoValor) }}</b>
            </div>
          </v-alert>
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="dialogCartao = false">Cancelar</v-btn>
          <v-btn color="primary" rounded="lg" :disabled="!cartaoBandeiraSel" @click="confirmarCartao">
            Adicionar pagamento
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Dialog: cadastro rápido de cliente (nome + telefone) -->
    <v-dialog v-model="dialogNovoCliente" max-width="440" persistent>
      <v-card rounded="xl">
        <v-card-title class="pa-4 pb-2 d-flex align-center gap-2 text-body-1 font-weight-bold">
          <v-icon color="primary">mdi-account-plus-outline</v-icon>
          Cadastrar cliente
        </v-card-title>
        <v-card-text class="pa-4 pt-2">
          <v-text-field v-model="ncNome" label="Nome *" variant="outlined" density="compact"
            class="mb-3" autofocus @keyup.enter="focarTelefone" />
          <v-text-field ref="inputNovoTel" v-model="ncTelefone" label="Telefone / WhatsApp *"
            placeholder="(00) 00000-0000" inputmode="tel" variant="outlined" density="compact"
            class="mb-3" :error-messages="ncTelefone && !telefoneOk ? 'Telefone incompleto' : ''"
            @update:model-value="ncTelefone = mascararTelefone($event)" @keyup.enter="salvarNovoCliente" />
          <v-text-field v-model="ncCpf" label="CPF (opcional)" placeholder="000.000.000-00"
            inputmode="numeric" variant="outlined" density="compact" class="mb-3"
            @update:model-value="ncCpf = formatarCpf($event)" @keyup.enter="salvarNovoCliente" />
          <v-text-field v-model="ncNascimento" label="Data de nascimento (opcional)" type="date"
            variant="outlined" density="compact" hide-details
            hint="Ativa a mensagem de aniversário no WhatsApp" persistent-hint />
        </v-card-text>
        <v-divider />
        <v-card-actions class="pa-3 justify-end">
          <v-btn variant="text" @click="dialogNovoCliente = false">Cancelar</v-btn>
          <v-btn color="primary" rounded="lg" :loading="salvandoCliente"
            :disabled="!ncNome.trim() || !telefoneOk" @click="salvarNovoCliente">Salvar e selecionar</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Dialog: cupom de sorteio -->
    <v-dialog v-model="dialogSorteio" max-width="440" persistent>
      <v-card rounded="xl">
        <v-card-title class="pa-4 pb-2 d-flex align-center gap-2 text-body-1 font-weight-bold">
          <v-icon color="deep-purple">mdi-ticket-confirmation-outline</v-icon>
          Cliente concorre ao sorteio!
        </v-card-title>
        <v-card-text class="pa-4 pt-2">
          <v-alert type="success" variant="tonal" density="compact" class="mb-3">
            Compra de <b>R$ {{ fmt(scValor) }}</b> — concorre a <b>{{ sorteioAtivo?.nome }}</b>
            com <b>{{ textoNumeros(numerosDaSorte(sorteioAtivo, scValor)) }}</b>.
            Preencha os dados para gerar o cupom.
          </v-alert>
          <v-text-field v-model="scNome" label="Nome *" variant="outlined" density="compact"
            class="mb-3" autofocus />
          <v-text-field v-model="scTelefone" label="Telefone / WhatsApp *"
            placeholder="(00) 00000-0000" inputmode="tel" variant="outlined" density="compact" class="mb-3"
            :error-messages="scTelefone && !scTelefoneOk ? 'Telefone incompleto' : ''"
            @update:model-value="scTelefone = mascararTelefone($event)" />
          <v-text-field v-model="scCpf" label="CPF (opcional)" placeholder="000.000.000-00"
            inputmode="numeric" variant="outlined" density="compact" class="mb-3"
            @update:model-value="scCpf = formatarCpf($event)" />
          <v-text-field v-model="scNascimento" label="Data de nascimento (opcional)" type="date"
            variant="outlined" density="compact" hide-details
            hint="Ativa a mensagem de aniversário no WhatsApp" persistent-hint />
        </v-card-text>
        <v-divider />
        <v-card-actions class="pa-3 justify-end">
          <v-btn variant="text" @click="dialogSorteio = false">Agora não</v-btn>
          <v-btn color="deep-purple" rounded="lg" :loading="gerandoCupom"
            :disabled="!scNome.trim() || !scTelefoneOk" @click="gerarCupomSorteio">
            Gerar e imprimir cupom
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Dialog: vendas em espera -->
    <v-dialog v-model="dialogEspera" max-width="520">
      <v-card rounded="xl">
        <v-card-title class="pa-4 pb-2 d-flex align-center gap-2 text-body-1 font-weight-bold">
          <v-icon color="warning">mdi-pause-circle-outline</v-icon>
          Vendas em espera <v-spacer />
          <v-btn icon="mdi-close" variant="text" @click="dialogEspera = false" />
        </v-card-title>
        <v-card-text class="pa-4 pt-2">
          <div v-if="!vendasEmEspera.length" class="text-center text-medium-emphasis pa-4">
            Nenhuma venda em espera. Use ⏸ para guardar a venda atual e atender outro cliente.
          </div>
          <v-list v-else density="compact">
            <v-list-item v-for="v in vendasEmEspera" :key="v.id" rounded="lg" class="mb-1"
              @click="retomarVenda(v.id)">
              <template #prepend><v-icon color="warning">mdi-cart-outline</v-icon></template>
              <v-list-item-title class="font-weight-medium">
                {{ v.clienteNome || 'Sem cliente' }} — {{ v.itens.length }} item(ns)
              </v-list-item-title>
              <v-list-item-subtitle>
                R$ {{ fmt(v.totalResumo) }} · {{ new Date(v.criadoEm).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' }) }}
              </v-list-item-subtitle>
              <template #append>
                <v-btn icon="mdi-play" size="small" variant="text" color="success"
                  title="Retomar" @click.stop="retomarVenda(v.id)" />
                <v-btn icon="mdi-delete-outline" size="small" variant="text" color="error"
                  title="Descartar" @click.stop="descartarEspera(v.id)" />
              </template>
            </v-list-item>
          </v-list>
        </v-card-text>
      </v-card>
    </v-dialog>

    <!-- Dialog: sangria / reforço de caixa -->
    <v-dialog v-model="dialogCaixaMov" max-width="420" persistent>
      <v-card rounded="xl">
        <v-card-title class="pa-4 pb-2 d-flex align-center gap-2 text-body-1 font-weight-bold">
          <v-icon color="deep-purple">mdi-cash-register</v-icon>
          Movimentação de caixa
        </v-card-title>
        <v-card-text class="pa-4 pt-2">
          <v-btn-toggle v-model="caixaMovTipo" mandatory density="compact" variant="outlined"
            rounded="lg" class="mb-3 d-flex">
            <v-btn value="sangria" class="flex-grow-1"><v-icon start>mdi-cash-minus</v-icon>Sangria</v-btn>
            <v-btn value="reforco" class="flex-grow-1"><v-icon start>mdi-cash-plus</v-icon>Reforço</v-btn>
          </v-btn-toggle>
          <v-text-field v-model.number="caixaMovValor" label="Valor (R$) *" type="number" min="0"
            prefix="R$" variant="outlined" density="compact" class="mb-3" autofocus
            @keyup.enter="confirmarCaixaMov" />
          <v-text-field v-model="caixaMovDescricao"
            :label="caixaMovTipo === 'sangria' ? 'Motivo (ex.: retirada p/ cofre)' : 'Motivo (ex.: troco inicial)'"
            variant="outlined" density="compact" @keyup.enter="confirmarCaixaMov" />
        </v-card-text>
        <v-divider />
        <v-card-actions class="pa-3 justify-end">
          <v-btn variant="text" @click="dialogCaixaMov = false">Cancelar</v-btn>
          <v-btn color="primary" rounded="lg" :loading="salvandoCaixaMov"
            :disabled="!caixaMovValor || caixaMovValor <= 0" @click="confirmarCaixaMov">Confirmar</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Dialog: crediário (parcelas + entrada; exige cliente) -->
    <v-dialog v-model="dialogCrediario" max-width="440">
      <v-card rounded="xl">
        <v-card-title class="pa-4 pb-2 d-flex align-center gap-2 text-body-1 font-weight-bold">
          <v-icon color="deep-purple">mdi-account-credit-card-outline</v-icon>
          Crediário
        </v-card-title>
        <v-card-text class="pa-4 pt-2">
          <v-alert v-if="clienteSelecionadoNome" type="info" variant="tonal" density="compact" class="mb-3">
            Cliente: <b>{{ clienteSelecionadoNome }}</b>
          </v-alert>
          <v-row dense>
            <v-col cols="6">
              <v-text-field v-model.number="crediarioParcelas" label="Nº de parcelas *"
                type="number" min="1" max="60" variant="outlined" density="compact" hide-details />
            </v-col>
            <v-col cols="6">
              <v-text-field v-model.number="crediarioEntrada" label="Entrada (R$)"
                type="number" min="0" prefix="R$" variant="outlined" density="compact" hide-details />
            </v-col>
          </v-row>
          <v-alert type="info" variant="tonal" density="compact" class="mt-3">
            <div class="d-flex justify-space-between"><span>Valor financiado</span><b>R$ {{ fmt(crediarioValor) }}</b></div>
            <div class="d-flex justify-space-between">
              <span>{{ crediarioParcelas }}x de</span>
              <b>R$ {{ fmt(crediarioValorParcela) }}</b>
            </div>
          </v-alert>
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="dialogCrediario = false">Cancelar</v-btn>
          <v-btn color="deep-purple" rounded="lg"
            :disabled="!(crediarioParcelas >= 1) || crediarioEntrada >= crediarioValorBase"
            @click="confirmarCrediario">
            Adicionar pagamento
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Dialog: venda por peso (gramas) -->
    <v-dialog v-model="dialogPeso" max-width="420">
      <v-card rounded="xl">
        <v-card-title class="pa-4 pb-2 d-flex align-center gap-2 text-body-1 font-weight-bold">
          <v-icon color="teal">mdi-scale</v-icon>Produto por peso
        </v-card-title>
        <v-card-text class="pa-4 pt-2">
          <div class="text-body-2 font-weight-medium mb-1">{{ produtoPeso?.descricao }}</div>
          <div class="text-caption text-medium-emphasis mb-3">
            R$ {{ fmt(produtoPeso?.precoVenda ?? 0) }} / KG
            · R$ {{ fmt(precoPor100g) }} / 100g
          </div>
          <v-text-field ref="inputGramas" v-model.number="gramas" label="Peso (gramas) *"
            type="number" min="0" suffix="g" variant="outlined" density="compact"
            autofocus hide-details @keyup.enter="confirmarPeso" />
          <div class="d-flex flex-wrap gap-1 mt-2">
            <v-chip v-for="g in [100, 200, 250, 500, 1000]" :key="g" size="small"
              variant="tonal" color="teal" @click="gramas = g">{{ g }}g</v-chip>
          </div>
          <v-alert v-if="gramas > 0" type="info" variant="tonal" density="compact" class="mt-3">
            {{ (gramas / 1000).toLocaleString('pt-BR', { maximumFractionDigits: 3 }) }} KG ·
            Total: <b>R$ {{ fmt(totalPeso) }}</b>
          </v-alert>
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="dialogPeso = false">Cancelar</v-btn>
          <v-btn color="teal" rounded="lg" :disabled="!(gramas > 0)" @click="confirmarPeso">
            Adicionar
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="dialogScanner" max-width="420" persistent>
      <v-card rounded="xl">
        <v-card-title class="pa-4 pb-2 d-flex align-center">
          <v-icon start color="primary">mdi-barcode-scan</v-icon>
          Escanear código de barras
          <v-spacer />
          <v-btn icon size="small" variant="text" @click="fecharScanner">
            <v-icon>mdi-close</v-icon>
          </v-btn>
        </v-card-title>
        <v-card-text class="pa-0">
          <!-- Viewfinder da câmera -->
          <div class="pdv-scanner-wrap">
            <video ref="videoScanner" class="pdv-scanner-video" autoplay playsinline muted />
            <div class="pdv-scanner-overlay">
              <div class="pdv-scanner-frame" />
            </div>
            <div v-if="scannerStatus" class="pdv-scanner-status">{{ scannerStatus }}</div>
          </div>

          <!-- Fallback: captura por foto (iOS Safari) -->
          <div v-if="usarFotoFallback" class="pa-4 text-center">
            <v-icon size="40" color="primary" class="mb-2">mdi-camera</v-icon>
            <div class="text-body-2 text-medium-emphasis mb-4">
              Tire uma foto do código de barras
            </div>
            <input
              ref="inputFoto"
              type="file"
              accept="image/*"
              capture="environment"
              style="display:none"
              @change="lerFoto"
            />
            <v-btn color="primary" prepend-icon="mdi-camera" @click="inputFoto?.click()">
              Abrir Câmera
            </v-btn>
          </div>
        </v-card-text>
        <v-card-actions class="pa-4 pt-2">
          <v-btn variant="text" prepend-icon="mdi-keyboard" @click="fecharScanner">
            Digitar manualmente
          </v-btn>
          <v-spacer />
          <v-select
            v-if="cameras.length > 1"
            v-model="cameraAtual"
            :items="cameras"
            item-title="label"
            item-value="deviceId"
            label="Câmera"
            variant="outlined"
            density="compact"
            hide-details
            style="max-width:160px"
            @update:model-value="trocarCamera"
          />
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- ══ MODAL ATALHOS ══════════════════════════════════════════ -->
    <v-dialog v-model="modalAtalhos" max-width="500">
      <v-card rounded="xl">
        <v-card-title class="pa-4 pb-2 d-flex align-center">
          <v-icon icon="mdi-keyboard-outline" class="mr-2" />
          Ajuda do PDV
        </v-card-title>
        <v-card-text class="pa-4 pt-2">
          <div class="text-subtitle-2 font-weight-bold mb-2">
            <v-icon size="16" color="primary" class="mr-1">mdi-map-marker-path</v-icon>
            Como operar uma venda
          </div>
          <ol class="pdv-passos mb-4">
            <li>Abra o caixa informando o <b>local de estoque</b> e o fundo de troco.</li>
            <li>Escaneie ou digite o <b>código/nome</b> do produto e tecle <kbd>Enter</kbd> para adicionar.</li>
            <li>Ajuste as <b>quantidades</b> pelos botões +/− ou digitando; aplique <b>desconto</b> (<kbd>F2</kbd>) se necessário.</li>
            <li>Opcional: informe o <b>cliente</b> (<kbd>F3</kbd>) e o <b>CPF/CNPJ</b> na nota (<kbd>F9</kbd>).</li>
            <li>Escolha a <b>forma de pagamento</b> e confira o troco; use <kbd>F5</kbd> para dinheiro exato.</li>
            <li>Clique em <b>Finalizar Venda</b> (<kbd>F10</kbd>). O comprovante e o QR Code da NFC-e aparecem ao final.</li>
          </ol>
          <div class="text-subtitle-2 font-weight-bold mb-2">Atalhos de teclado</div>
          <div class="atalhos-grid">
            <div v-for="a in atalhos" :key="a.key" class="atalho-linha">
              <kbd class="atalho-key">{{ a.key }}</kbd>
              <span class="text-body-2">{{ a.descricao }}</span>
            </div>
          </div>
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn color="primary" variant="tonal" @click="modalAtalhos = false">Fechar</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- ══ MODAL BUSCA DE PRODUTO ════════════════════════════════ -->
    <v-dialog v-model="dialogProdutos" max-width="580">
      <v-card rounded="xl">
        <v-card-title class="pa-4">
          <v-icon icon="mdi-magnify" class="mr-2" />
          Selecionar Produto
        </v-card-title>
        <v-card-text class="pa-0">
          <v-list density="compact">
            <v-list-item
              v-for="(p, i) in produtosBusca"
              :key="p.id"
              class="px-4 py-2"
              rounded
              @click="adicionarProduto(p)"
            >
              <template #prepend>
                <div class="pdv-busca-num mr-3">{{ i + 1 }}</div>
              </template>
              <template #title>
                <span class="text-body-2 font-weight-medium">{{ p.descricao }}</span>
              </template>
              <template #subtitle>
                <span>{{ p.codigo }}</span>
                <span class="mx-1 opacity-40">·</span>
                <span>{{ p.unidadeSigla }}</span>
              </template>
              <template #append>
                <span class="text-body-2 font-weight-bold text-success">
                  R$ {{ fmt(p.precoVenda) }}
                </span>
              </template>
            </v-list-item>
          </v-list>
        </v-card-text>
      </v-card>
    </v-dialog>

    <!-- ══ DIALOG DESCONTO POR ITEM ══════════════════════════════ -->
    <v-dialog v-model="dialogDescontoItem" max-width="400">
      <v-card rounded="xl" class="pa-4">
        <div class="text-subtitle-1 font-weight-bold mb-1">Desconto no Item</div>
        <div class="text-body-2 text-medium-emphasis">
          {{ itemSelecionado !== null ? itens[itemSelecionado]?.descricao : '' }}
        </div>
        <div class="text-caption text-medium-emphasis mb-3">
          Subtotal do item: R$ {{ fmt(baseDescontoItem) }}
        </div>
        <div class="d-flex ga-2">
          <v-text-field v-model.number="descontoItemTemp" label="Desconto R$" prefix="R$"
            type="number" variant="outlined" density="compact" autofocus
            @update:model-value="sincrDescontoItem('reais')" />
          <v-text-field v-model.number="descontoItemPctTemp" label="Desconto %" suffix="%"
            type="number" variant="outlined" density="compact"
            @update:model-value="sincrDescontoItem('pct')" />
        </div>
        <div class="d-flex justify-end ga-2 mt-2">
          <v-btn variant="text" @click="dialogDescontoItem = false">Cancelar</v-btn>
          <v-btn color="primary" @click="aplicarDescontoItem">Aplicar</v-btn>
        </div>
      </v-card>
    </v-dialog>

    <!-- ══ DIALOG LINK MANUAL (portal da Rede) ═══════════════════ -->
    <v-dialog v-model="linkManualDialog" max-width="460" persistent>
      <v-card rounded="xl">
        <v-card-text class="pa-5">
          <div class="text-h6 font-weight-bold mb-1">Link de pagamento (Rede)</div>
          <div class="text-body-2 text-medium-emphasis mb-4">
            Gere o link no portal da Rede com os dados abaixo e cole aqui.
          </div>

          <div class="text-caption font-weight-bold mb-1">1. Dados para o portal (clique para copiar)</div>
          <div class="pdv-link-box mb-2" @click="copiarTexto(linkManualDescricao, 'Descrição copiada.')">
            <span class="pdv-link-txt"><b>Nome do produto:</b> {{ linkManualDescricao }}</span>
            <v-icon size="18" color="teal">mdi-content-copy</v-icon>
          </div>
          <div class="pdv-link-box mb-2" @click="copiarTexto(fmt(valorAReceber), 'Valor copiado.')">
            <span class="pdv-link-txt"><b>Valor:</b> R$ {{ fmt(valorAReceber) }}</span>
            <v-icon size="18" color="teal">mdi-content-copy</v-icon>
          </div>
          <div class="text-caption text-medium-emphasis mb-3">Prazo sugerido: 1 dia.</div>

          <v-btn block color="indigo" variant="tonal" rounded="lg" class="mb-4 text-none" prepend-icon="mdi-open-in-new"
            href="https://meu.userede.com.br/" target="_blank" rel="noopener noreferrer">
            2. Abrir portal da Rede (nova aba)
          </v-btn>

          <div class="text-caption font-weight-bold mb-1">3. Cole o link gerado</div>
          <v-text-field v-model="linkManualUrl" placeholder="https://..." variant="outlined" density="compact"
            hide-details prepend-inner-icon="mdi-link-variant" class="mb-4" />

          <div class="d-flex ga-2">
            <v-btn variant="text" class="text-none" style="flex:1 1 0;min-width:0" :disabled="salvandoLinkManual"
              @click="linkManualDialog = false">Voltar</v-btn>
            <v-btn color="success" class="text-none" style="flex:1 1 0;min-width:0" :loading="salvandoLinkManual"
              :disabled="!/^https?:\/\/\S+$/.test(linkManualUrl.trim())" @click="salvarLinkManual">
              Salvar e enviar
            </v-btn>
          </div>
        </v-card-text>
      </v-card>
    </v-dialog>

    <!-- ══ DIALOG PIX (REDE) ═════════════════════════════════════ -->
    <v-dialog v-model="pixDialog" max-width="420" persistent>
      <v-card rounded="xl">
        <v-card-text class="pa-5 text-center">
          <template v-if="pixStatus !== 'pago'">
            <div class="text-h6 font-weight-bold mb-1">
              {{ pixMetodo === 'Cartao' ? 'Link de pagamento (cartão)' : 'Pix da entrega' }}
            </div>
            <div class="text-body-2 text-medium-emphasis mb-3">
              {{ entregaNome || 'Cliente' }} · <b>R$ {{ fmt(pixValor) }}</b>
            </div>
            <v-chip color="warning" variant="tonal" size="small" class="mb-3">
              <v-icon start size="16">mdi-timer-sand</v-icon>Aguardando pagamento…
            </v-chip>
            <v-img v-if="pixQrImage" :src="pixQrImage" width="180" height="180" class="mx-auto mb-3" />
            <div v-else-if="pixCopiaCola || pixUrl" class="mx-auto mb-3 pdv-qr-box">
              <canvas ref="pixQrCanvas" />
            </div>
            <v-btn block color="success" size="large" rounded="lg" prepend-icon="mdi-whatsapp"
              class="mb-2 text-none font-weight-bold" :loading="enviandoWhats" @click="enviarPixWhatsApp">
              Enviar pelo WhatsApp da loja
            </v-btn>
            <div class="pdv-link-box mb-1" @click="copiarPix" title="Clique para copiar">
              <span class="pdv-link-txt">{{ pixMetodo === 'Cartao' ? pixUrl : pixCopiaCola }}</span>
              <v-icon size="18" color="teal">mdi-content-copy</v-icon>
            </div>
            <div class="text-caption text-medium-emphasis mb-4">
              {{ pixMetodo === 'Cartao'
                ? 'Clique no link para copiar. A cliente paga no cartão (ou Pix) pela página da Rede.'
                : 'Clique no código para copiar.' }}
              <template v-if="pixManual">
                Quando a cliente pagar, confira no portal da Rede e clique <b>Confirmar pagamento</b> em <b>Entregas</b>.
              </template>
              <template v-else>Pode fechar: quando pagar, o sistema confirma sozinho e avisa em <b>Entregas</b>.</template>
            </div>
            <v-divider class="mb-3" />
            <div class="d-flex ga-2">
              <v-btn variant="text" class="text-none" style="flex:1 1 0;min-width:0" @click="fecharPix">Fechar e aguardar</v-btn>
              <v-btn v-if="!pixManual" variant="tonal" color="primary" class="text-none" prepend-icon="mdi-refresh"
                style="flex:1 1 0;min-width:0" :loading="verificandoPix" @click="verificarPixAgora">
                Verificar pagamento
              </v-btn>
            </div>
          </template>
          <template v-else>
            <v-avatar color="success" size="64" class="mb-3"><v-icon size="40" color="white">mdi-check</v-icon></v-avatar>
            <div class="text-h6 font-weight-bold mb-1">Pagamento confirmado!</div>
            <div class="text-body-2 text-medium-emphasis mb-4">Entrega liberada e romaneio impresso.</div>
            <v-btn block color="success" size="large" rounded="lg" @click="fecharPix">Nova venda</v-btn>
          </template>
        </v-card-text>
      </v-card>
    </v-dialog>

    <!-- ══ DIALOG COMPROVANTE ════════════════════════════════════ -->
    <v-dialog v-model="dialogComprovante" max-width="440" persistent>
      <v-card rounded="xl">
        <v-card-text class="pa-5">
          <div class="text-center mb-4">
            <div class="pdv-check-circle mb-2">
              <v-icon icon="mdi-check" size="36" color="white" />
            </div>
            <div class="text-h5 font-weight-bold mt-3">Venda Finalizada!</div>
            <div class="text-body-2 text-medium-emphasis mt-1">Cupom Nº {{ ultimaVendaNumero }}</div>
          </div>

          <!-- Valores -->
          <div class="pdv-comprovante-valores mb-4">
            <div class="pdv-cv-linha">
              <span>Total da venda</span>
              <strong class="text-success">R$ {{ fmt(ultimaVendaTotal) }}</strong>
            </div>
            <div v-if="ultimaVendaTroco > 0" class="pdv-cv-linha">
              <span>Troco</span>
              <strong>R$ {{ fmt(ultimaVendaTroco) }}</strong>
            </div>
          </div>

          <!-- QR Code NFC-e -->
          <div v-if="ultimaVendaQrCode" class="text-center mb-4">
            <div class="text-caption text-medium-emphasis mb-2">
              <v-icon size="14" class="mr-1">mdi-qrcode</v-icon>
              NFC-e — consulte sua nota fiscal
            </div>
            <div class="d-inline-block pa-2 rounded-xl" style="background:#fff">
              <canvas ref="canvasQr" width="160" height="160" />
            </div>
            <div class="text-caption text-medium-emphasis mt-1 font-mono">
              {{ ultimaVendaChave?.substring(0, 22) }}…
            </div>
          </div>

          <v-alert v-else type="info" variant="tonal" density="compact" class="mb-4" rounded="lg">
            Cupom fiscal (NFC-e) não emitido para esta venda.
          </v-alert>

          <v-alert v-for="g in numerosGerados" :key="g.promocaoId" type="success" variant="tonal" density="compact"
            class="mb-4" rounded="lg" icon="mdi-ticket-confirmation-outline">
            <b>{{ g.nome }}</b> ganhou {{ textoNumeros(g.numeros.length) }}: <b>{{ g.numeros.join(', ') }}</b>.
            O cupom é impresso ao clicar em <b>Nova Venda</b>.
          </v-alert>

          <v-alert v-if="sorteioPendente" type="success" variant="tonal" density="compact" class="mb-4" rounded="lg"
            icon="mdi-ticket-confirmation-outline">
            Cliente <b>concorre ao sorteio</b>! Ao clicar em <b>Nova Venda</b> abre o cupom para preencher.
          </v-alert>

          <v-row dense>
            <v-col cols="6">
              <v-btn block color="primary" variant="outlined" rounded="lg"
                prepend-icon="mdi-printer" @click="imprimirComprovante">
                Imprimir
              </v-btn>
            </v-col>
            <v-col cols="6">
              <v-btn block color="success" rounded="lg"
                prepend-icon="mdi-plus" @click="novaVenda">
                Nova Venda
              </v-btn>
            </v-col>
          </v-row>
        </v-card-text>
      </v-card>
    </v-dialog>

    <!-- ══ DIALOG: ABRIR CAIXA ══════════════════════════════════════ -->
    <v-dialog v-model="dialogAbrirCaixa" max-width="420" persistent :scrim="true">
      <v-card rounded="xl">
        <v-card-text class="pa-6 text-center">
          <v-avatar color="warning" size="64" class="mb-4">
            <v-icon icon="mdi-cash-register" size="36" color="white" />
          </v-avatar>
          <div class="text-h6 font-weight-bold mb-1">Nenhum caixa aberto</div>
          <div class="text-body-2 text-medium-emphasis mb-6">
            Informe o saldo inicial em dinheiro para abrir o caixa de hoje.
          </div>

          <v-select v-if="locaisCaixa.length"
            v-model="localEstoqueIdCaixa" :items="locaisCaixa"
            item-title="nome" item-value="id"
            label="Local de Estoque *"
            variant="outlined" density="comfortable" class="mb-3"
          />
          <v-text-field
            v-model.number="saldoInicial"
            label="Fundo de troco inicial (R$)"
            type="number"
            prefix="R$"
            variant="outlined"
            density="comfortable"
            autofocus
            class="mb-2"
            @keyup.enter="abrirCaixa"
          />

          <div class="text-caption text-medium-emphasis mb-4">
            <v-icon size="14" class="mr-1">mdi-information-outline</v-icon>
            Operador: <strong>{{ nomeOperador }}</strong> ·
            {{ new Date().toLocaleDateString('pt-BR', { weekday:'long', day:'numeric', month:'long' }) }}
          </div>

          <v-btn block color="primary" size="large" rounded="lg"
            :loading="abrindoCaixa" @click="abrirCaixa">
            <v-icon start>mdi-lock-open-variant-outline</v-icon>
            Abrir Caixa
          </v-btn>
          <v-btn block variant="text" class="mt-2" to="/pdv/sessoes">
            Ver histórico de sessões
          </v-btn>
        </v-card-text>
      </v-card>
    </v-dialog>

    <!-- Todas as ofertas ativas (para o operador oferecer ao cliente) -->
    <v-dialog v-model="dialogOfertas" max-width="560" scrollable>
      <v-card rounded="xl">
        <v-card-title class="pa-4 pb-2 d-flex align-center gap-2 text-body-1 font-weight-bold">
          <v-icon icon="mdi-bullhorn-variant" color="deep-orange" />
          Ofertas ativas — informe ao cliente
          <v-chip size="small" color="deep-orange" variant="tonal" class="ml-1">{{ todasPromocoes.length }}</v-chip>
          <v-spacer />
          <v-btn icon="mdi-close" variant="text" size="small" @click="dialogOfertas = false" />
        </v-card-title>
        <v-divider />
        <v-card-text class="pa-0">
          <div v-if="!todasPromocoes.length" class="pa-6 text-center text-medium-emphasis">Nenhuma oferta ativa.</div>
          <v-list v-else density="comfortable">
            <v-list-item v-for="(p, i) in todasPromocoes" :key="i">
              <template #prepend>
                <v-avatar size="26" color="deep-orange" variant="tonal" class="mr-2">
                  <span class="text-caption font-weight-bold">{{ i + 1 }}</span>
                </v-avatar>
              </template>
              <v-list-item-title class="text-body-2" style="white-space:normal">{{ p }}</v-list-item-title>
            </v-list-item>
          </v-list>
        </v-card-text>
        <v-divider />
        <v-card-actions class="pa-3 justify-end">
          <v-btn variant="text" @click="dialogOfertas = false">Fechar</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

  </div>
</template>

<script setup lang="ts">
// PDV — layout profissional v2
import { ref, computed, onMounted, onUnmounted, nextTick, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useDisplay } from 'vuetify'
import api from '@/composables/useApi'
import { useAuthStore } from '@/stores/auth'
import { useNotifStore } from '@/stores/notif'
import { useUiStore } from '@/stores/ui'
import QRCode from 'qrcode'
import { formatarCpf, maskCnpj, cpfRaw, cnpjRaw, formatarCpfCnpj } from '@/utils/documento'
import { BrowserMultiFormatReader } from '@zxing/browser'

const auth = useAuthStore()
const notif = useNotifStore()
const ui = useUiStore()
const { mobile } = useDisplay()

// ── Tela cheia (desktop) ──────────────────────────────────────────
const emTelaCheia = ref(false)
function alternarTelaCheia() {
  if (!document.fullscreenElement) document.documentElement.requestFullscreen?.()
  else document.exitFullscreen?.()
}
function onFullscreenChange() { emTelaCheia.value = !!document.fullscreenElement }

// ── Tipos ────────────────────────────────────────────────────────
interface ItemVenda {
  produtoId: string; descricao: string; codigo: string
  precoUnitario: number; quantidade: number; total: number
  unidade: string; desconto: number; porPeso?: boolean
}
interface Pagamento {
  tipo: string; valor: number
  operadoraId?: string | null; parcelas?: number
  taxa?: number; liquido?: number; operadoraNome?: string
  crediarioParcelas?: number; crediarioEntrada?: number
}
interface Operadora {
  id: string; nome: string; cor?: string; bandeiras?: string[]
  taxaDebito: number
  taxaCreditoVista: number; taxaCreditoParcelado: number
  prazoDebito: number; prazoCreditoVista: number; prazoCreditoParcelado: number
}
interface OpcaoCartao { label: string; operadoraId: string; cor?: string }
interface Produto {
  id: string; descricao: string; codigo: string; precoVenda: number
  unidadeSigla: string; vendidoFracionado?: boolean; codigoPlu?: number | null
}
interface Cliente { id: string; nome: string; cpfCnpj?: string | null; telefone?: string | null; celular?: string | null }
interface Colaborador { id: string; nome: string; perfil: string; localEstoqueId?: string | null }

// ── Refs ─────────────────────────────────────────────────────────
const inputCodigo = ref()
const inputCliente = ref()
const inputGramas = ref()
const inputDesconto = ref()
const inputCpf = ref()
const canvasQr = ref<HTMLCanvasElement | null>(null)

const codigoDigitado = ref('')
const itens = ref<ItemVenda[]>([])
const itemSelecionado = ref<number | null>(null)
const desconto = ref(0)
const descontoReais = ref(0)
const descontoPct = ref(0)
const pagamentos = ref<Pagamento[]>([])
const clienteId = ref<string | null>(null)

// ── Cashback do Clube de Promoções ────────────────────────────────
interface CashbackInfo {
  membro: boolean; saldo: number; podeResgatar: boolean
  minimoResgate: number; limiteUsoPercent: number; nomeClube: string; clubeAtivo: boolean
}
const cashbackInfo = ref<CashbackInfo | null>(null)
const usarCashback = ref(false)

// ── Cartão: operadoras + diálogo de seleção ───────────────────────
const operadoras = ref<Operadora[]>([])
const dialogCartao = ref(false)
const cartaoTipo = ref<'Crédito' | 'Débito'>('Crédito')
const cartaoBandeiraSel = ref<OpcaoCartao | null>(null)
const cartaoParcelas = ref(1)

// Bandeiras que o caixa escolhe. Cada bandeira já pertence a uma maquininha
// (operadora) cadastrada — usamos a taxa dela por trás, sem exibir ao caixa.
// Se a mesma bandeira estiver em duas maquininhas, vale a primeira (ordem por nome).
const opcoesCartao = computed<OpcaoCartao[]>(() => {
  const comBandeira = operadoras.value.flatMap(o =>
    (o.bandeiras ?? []).map(b => ({ label: b, operadoraId: o.id, cor: o.cor })))
  if (comBandeira.length) {
    const vistos = new Set<string>()
    return comBandeira.filter(x => (vistos.has(x.label) ? false : vistos.add(x.label)))
  }
  // Sem bandeiras cadastradas: cai para as próprias maquininhas.
  return operadoras.value.map(o => ({ label: o.nome, operadoraId: o.id, cor: o.cor }))
})
const buscaCliente = ref('')
const clientes = ref<Cliente[]>([])
const buscandoCliente = ref(false)
const dialogProdutos = ref(false)
const dialogDescontoItem = ref(false)
const descontoItemTemp = ref(0)
const descontoItemPctTemp = ref(0)
const produtosBusca = ref<Produto[]>([])
const dialogComprovante = ref(false)
const modalAtalhos = ref(false)
const finalizando = ref(false)
const colaboradores = ref<Colaborador[]>([])
const colaboradorId = ref('')
const cpfConsumidor = ref('')
const tipoDocConsumidor = ref<'cpf' | 'cnpj'>('cpf')

// Comprovante
const ultimaVendaNumero = ref('')
const ultimaVendaId = ref('')
const ultimaVendaTotal = ref(0)
const ultimaVendaTroco = ref(0)
const ultimaVendaQrCode = ref<string | null>(null)
const ultimaVendaChave = ref<string | null>(null)
const ultimaVendaAutorizada = ref(false)

// ── Sessão de caixa ──────────────────────────────────────────────
const sessaoAtual = ref<{ id: string; numero: number; abertoEm: string; localEstoqueId?: string | null } | null>(null)
// Quando a loja do caixa fica conhecida (abriu/retomou caixa), recarrega banner + preços promo da loja.
watch(sessaoAtual, () => { carregarPromocoes(); carregarPrecosPromo() })

// Só os colaboradores da LOJA do caixa (ou da loja selecionada no topo), sem
// Administrador. IPANEMA mostra IPANEMA e RIO CLARO mostra RIO CLARO.
const vendedoresDaLoja = computed(() => {
  const loja = sessaoAtual.value?.localEstoqueId ?? auth.lojaAtualId
  return colaboradores.value.filter(u =>
    u.perfil !== 'Administrador' && u.perfil !== 'Contador' &&
    (!loja || u.localEstoqueId === loja))
})
// Garante que o vendedor selecionado seja um da loja; senão, o primeiro.
watch(vendedoresDaLoja, (lista) => {
  if (!lista.find(u => u.id === colaboradorId.value))
    colaboradorId.value = lista[0]?.id ?? ''
}, { immediate: true })

const dialogAbrirCaixa = ref(false)
const abrindoCaixa = ref(false)
const saldoInicial = ref<number>(0)
const verificandoCaixa = ref(true)

const locaisCaixa = ref<any[]>([])
// Pré-seleciona a loja/unidade do colaborador logado (se tiver vínculo).
const localEstoqueIdCaixa = ref<string | null>(auth.usuario?.localEstoqueId ?? null)

async function verificarSessaoCaixa() {
  verificandoCaixa.value = true
  try {
    const r = await api.get('/pdv/sessoes/aberta', { params: { empresaId: auth.empresaId, usuarioId: auth.usuario?.id } })
    if (r.data?.id) {
      sessaoAtual.value = r.data
    } else {
      // Carrega locais de estoque e abre o dialog
      const loc = await api.get('/locais-estoque', { params: { empresaId: auth.empresaId } }).catch(() => ({ data: [] }))
      locaisCaixa.value = loc.data ?? []
      dialogAbrirCaixa.value = true
    }
  } catch {
    sessaoAtual.value = { id: 'dev', numero: 1, abertoEm: new Date().toISOString() }
  } finally {
    verificandoCaixa.value = false
  }
}

async function abrirCaixa() {
  if (!localEstoqueIdCaixa.value && locaisCaixa.value.length) {
    notif.aviso('Selecione o local de estoque.')
    return
  }
  abrindoCaixa.value = true
  try {
    const enviar = (forcar: boolean) => api.post('/pdv/sessoes/abrir', {
      empresaId: auth.empresaId,
      usuarioId: auth.usuario?.id,
      localEstoqueId: localEstoqueIdCaixa.value,
      saldoAbertura: saldoInicial.value,
      forcar,
    })
    let r
    try {
      r = await enviar(false)
    } catch (e: any) {
      // 409 = já há caixa aberto nesta loja → pede confirmação e reenvia com forçar
      if (e?.response?.status === 409 && e.response.data?.exigeConfirmacao) {
        if (!confirm(e.response.data.mensagem + '\n\nAbrir outro caixa mesmo assim?')) {
          abrindoCaixa.value = false
          return
        }
        r = await enviar(true)
      } else {
        throw e
      }
    }
    // O endpoint 'abrir' retorna apenas { id }; completa os dados da sessão localmente.
    sessaoAtual.value = {
      id: r.data.id,
      numero: r.data.numero ?? 1,
      abertoEm: new Date().toISOString(),
      localEstoqueId: localEstoqueIdCaixa.value,
    }
    dialogAbrirCaixa.value = false
    notif.ok('Caixa aberto!')
  } catch (e: any) {
    notif.erro(e?.response?.data?.mensagem ?? 'Não foi possível abrir o caixa.')
  } finally {
    abrindoCaixa.value = false
  }
}

// Hora
const horaAtual = ref('')
let clockTimer: ReturnType<typeof setInterval>
function atualizarHora() {
  horaAtual.value = new Date().toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })
}

const nomeOperador = computed(() => auth.usuario?.nome?.split(' ')[0] ?? 'Operador')

// ── Computed ──────────────────────────────────────────────────────
const totalItens = computed(() => itens.value.reduce((s, i) => s + i.quantidade, 0))
const subtotal = computed(() => itens.value.reduce((s, i) => s + i.total, 0))

// ── Promoção automática "menor valor" (ex.: levou 2+, o de menor valor ganha X% OFF) ──
// Peças elegíveis: itens por unidade contam pela quantidade; granel (por peso) conta 1.
const pecasElegiveis = computed(() =>
  itens.value.reduce((s, i) => s + (i.porPeso ? 1 : i.quantidade), 0))
// Valor de referência do "produto de menor valor": 1 unidade (por unidade) ou o
// valor da porção pesada (granel = preço/kg × quantidade). Nunca maior que a linha.
function valorRefPromo(it: ItemVenda): number {
  return it.porPeso ? it.precoUnitario * it.quantidade : it.precoUnitario
}
// Índice do item de MENOR valor (recebe o desconto), quando há promo e mín. de peças.
const promoItemIndex = computed(() => {
  const p = promoMenorValor.value
  if (!p || !itens.value.length) return -1
  const min = Math.max(2, Number(p.qtdeLeve) || 2)
  if (pecasElegiveis.value < min) return -1
  let idx = -1, menor = Infinity
  itens.value.forEach((it, i) => { const v = valorRefPromo(it); if (v < menor) { menor = v; idx = i } })
  return idx
})
// Valor do desconto da promo = X% do valor de referência, limitado ao total da linha.
const descontoPromo = computed(() => {
  const p = promoMenorValor.value
  if (!p || promoItemIndex.value < 0) return 0
  const it = itens.value[promoItemIndex.value]
  const bruto = (Number(p.desconto) / 100) * valorRefPromo(it)
  return Math.round(Math.min(bruto, it.total) * 100) / 100
})

// Base para calcular o teto do cashback (antes de aplicar o próprio cashback).
const totalAntesCashback = computed(() => Math.max(0, subtotal.value - desconto.value - descontoPromo.value))
const cashbackMax = computed(() => {
  const info = cashbackInfo.value
  if (!info || !info.podeResgatar) return 0
  const teto = info.limiteUsoPercent > 0
    ? Math.floor(totalAntesCashback.value * info.limiteUsoPercent) / 100
    : totalAntesCashback.value
  return Math.max(0, Math.round(Math.min(info.saldo, teto, totalAntesCashback.value) * 100) / 100)
})
const cashbackAplicado = computed(() => (usarCashback.value ? cashbackMax.value : 0))
const total = computed(() => Math.max(0, totalAntesCashback.value - cashbackAplicado.value))

// ── Entrega (tele-entrega): taxa FORA do fiscal ──
const ehEntrega = ref(false)
const taxaEntrega = ref(0)
const entregaNome = ref('')
const entregaTelefone = ref('')
const entregaEndereco = ref('')
const entregaCep = ref('')
const buscandoCep = ref(false)
const inputEndereco = ref<any>(null)
let ultimoCepBuscado = ''
// Busca o endereço pelo CEP (ViaCEP, grátis) e preenche rua/bairro/cidade.
async function buscarCep() {
  const cep = (entregaCep.value || '').replace(/\D/g, '')
  if (cep.length !== 8 || cep === ultimoCepBuscado) return
  ultimoCepBuscado = cep
  buscandoCep.value = true
  try {
    const r = await fetch(`https://viacep.com.br/ws/${cep}/json/`)
    const d = await r.json()
    if (d.erro) { notif.aviso('CEP não encontrado.'); return }
    entregaCep.value = `${cep.slice(0, 5)}-${cep.slice(5)}`
    entregaEndereco.value = `${d.logradouro || ''}${d.bairro ? ' - ' + d.bairro : ''}, ${d.localidade || ''}/${d.uf || ''}`.trim()
    notif.ok('Endereço preenchido — complete o número.')
    nextTick(() => inputEndereco.value?.focus?.())
  } catch {
    notif.erro('Falha ao buscar o CEP.')
  } finally { buscandoCep.value = false }
}

// ── Cobrança online (Rede): Pix + Cartão (link) ───────────────────
const redePix = ref(false)
const redeCartao = ref(false)
const gerandoPix = ref(false)
const gerandoCartao = ref(false)
const pixDialog = ref(false)
const pixMetodo = ref<'Pix' | 'Cartao'>('Pix')
const pixCopiaCola = ref('')     // Pix copia-e-cola
const pixUrl = ref('')           // Cartão: URL do link
const pixQrImage = ref<string | null>(null)
const pixVendaId = ref('')
const pixValor = ref(0)
const pixStatus = ref<'aguardando' | 'pago'>('aguardando')
const verificandoPix = ref(false)
const pixQrCanvas = ref<HTMLCanvasElement | null>(null)
let pixPollTimer: ReturnType<typeof setInterval> | null = null

async function carregarRedeConfig() {
  try {
    const r = await api.get('/pagamentos/rede/configurado')
    // Sandbox não cobra de verdade: em produção só mostra os botões da API com credencial real.
    const prod = r.data?.ambiente === 'producao' || import.meta.env.DEV
    redePix.value = prod && !!r.data?.pix
    redeCartao.value = prod && !!r.data?.cartao
  } catch { redePix.value = false; redeCartao.value = false }
}

// Cria a venda (iniciar + itens) e devolve o vendaId — sem finalizar.
async function criarVendaComItens(): Promise<string | null> {
  const localEstoqueId = sessaoAtual.value?.localEstoqueId || localEstoqueIdCaixa.value
  if (!localEstoqueId) { notif.erro('Nenhum local de estoque no caixa.'); return null }
  const r = await api.post<{ id: string }>('/vendas/iniciar', {
    empresaId: auth.empresaId, usuarioId: auth.usuario?.id,
    vendedorId: colaboradorId.value || auth.usuario?.id,
    localEstoqueId, clienteId: clienteId.value ?? null,
  })
  const vendaId = r.data.id
  for (let i = 0; i < itens.value.length; i++) {
    const item = itens.value[i]
    const descRs = Math.round((item.desconto + (i === promoItemIndex.value ? descontoPromo.value : 0)) * 100) / 100
    await api.post(`/vendas/${vendaId}/itens`, {
      produtoId: item.produtoId, quantidade: item.quantidade, precoUnitario: item.precoUnitario,
      descontoValor: descRs > 0 ? descRs : 0,
      totalInformado: Math.round((item.total + descRs) * 100) / 100,
    })
  }
  return vendaId
}

const dadosEntregaPayload = () => ({
  taxaEntrega: taxaEntrega.value || 0,
  entregaNome: entregaNome.value || null,
  entregaTelefone: entregaTelefone.value || null,
  entregaEndereco: entregaEndereco.value || null,
})

async function cobrarPixEntrega() {
  if (gerandoPix.value || !itens.value.length) return
  gerandoPix.value = true
  try {
    const vendaId = await criarVendaComItens()
    if (!vendaId) return
    const r = await api.post(`/pagamentos/pix/venda/${vendaId}`, dadosEntregaPayload())
    pixMetodo.value = 'Pix'
    pixVendaId.value = vendaId
    pixCopiaCola.value = r.data?.copiaCola ?? ''
    pixUrl.value = ''
    pixQrImage.value = r.data?.qrCodeImage ? `data:image/png;base64,${r.data.qrCodeImage}` : null
    pixValor.value = r.data?.valor ?? valorAReceber.value
    pixStatus.value = 'aguardando'
    pixDialog.value = true
    await nextTick()
    if (!pixQrImage.value && pixCopiaCola.value && pixQrCanvas.value)
      await QRCode.toCanvas(pixQrCanvas.value, pixCopiaCola.value, { width: 180, margin: 1 })
    iniciarPollingPix()
  } catch (e: any) {
    notif.erro(e?.response?.data?.mensagem ?? 'Falha ao gerar o Pix.')
  } finally { gerandoPix.value = false }
}

async function cobrarCartaoEntrega() {
  if (gerandoCartao.value || !itens.value.length) return
  gerandoCartao.value = true
  try {
    const vendaId = await criarVendaComItens()
    if (!vendaId) return
    const r = await api.post(`/pagamentos/link/venda/${vendaId}`, dadosEntregaPayload())
    pixMetodo.value = 'Cartao'
    pixVendaId.value = vendaId
    pixUrl.value = r.data?.url ?? ''
    pixCopiaCola.value = ''
    pixQrImage.value = null
    pixValor.value = r.data?.valor ?? valorAReceber.value
    pixStatus.value = 'aguardando'
    pixDialog.value = true
    await nextTick()
    if (pixUrl.value && pixQrCanvas.value)
      await QRCode.toCanvas(pixQrCanvas.value, pixUrl.value, { width: 180, margin: 1 })
    iniciarPollingPix()
  } catch (e: any) {
    notif.erro(e?.response?.data?.mensagem ?? 'Falha ao gerar o link de cartão.')
  } finally { gerandoCartao.value = false }
}

// ── Link manual (Rede sem integração: gera no portal e cola aqui) ──
const linkManualDialog = ref(false)
const linkManualUrl = ref('')
const salvandoLinkManual = ref(false)
const pixManual = ref(false)   // cobrança por link manual: confirmação é feita à mão em Entregas
const linkManualDescricao = computed(() =>
  `Pedido EcoGranel${entregaNome.value ? ' - ' + entregaNome.value : ''}`.slice(0, 60))

function abrirLinkManual() {
  if (!itens.value.length) return
  linkManualUrl.value = ''
  linkManualDialog.value = true
}
function abrirPortalRede() {
  window.open('https://meu.userede.com.br/', '_blank', 'noopener')
}
async function copiarTexto(txt: string, msg: string) {
  try { await navigator.clipboard.writeText(txt); notif.ok(msg) } catch { notif.aviso('Copie manualmente.') }
}
async function salvarLinkManual() {
  if (salvandoLinkManual.value) return
  salvandoLinkManual.value = true
  try {
    const vendaId = await criarVendaComItens()
    if (!vendaId) return
    const r = await api.post(`/pagamentos/link-manual/venda/${vendaId}`,
      { url: linkManualUrl.value.trim(), ...dadosEntregaPayload() })
    linkManualDialog.value = false
    pixMetodo.value = 'Cartao'
    pixManual.value = true
    pixVendaId.value = vendaId
    pixUrl.value = r.data?.url ?? linkManualUrl.value.trim()
    pixCopiaCola.value = ''
    pixQrImage.value = null
    pixValor.value = r.data?.valor ?? valorAReceber.value
    pixStatus.value = 'aguardando'
    pixDialog.value = true
    await nextTick()
    if (pixUrl.value && pixQrCanvas.value)
      await QRCode.toCanvas(pixQrCanvas.value, pixUrl.value, { width: 180, margin: 1 })
  } catch (e: any) {
    notif.erro(e?.response?.data?.mensagem ?? 'Falha ao salvar o link.')
  } finally { salvandoLinkManual.value = false }
}

function iniciarPollingPix() {
  pararPollingPix()
  pixPollTimer = setInterval(() => consultarPix(false), 5000)
}
function pararPollingPix() { if (pixPollTimer) { clearInterval(pixPollTimer); pixPollTimer = null } }

async function consultarPix(manual: boolean) {
  if (!pixVendaId.value || pixStatus.value === 'pago') return
  if (manual) verificandoPix.value = true
  try {
    const r = await api.get(`/pagamentos/venda/${pixVendaId.value}/status`)
    if (r.data?.pago) await onPixPago()
    else if (manual) notif.aviso('Ainda não identificamos o pagamento.')
  } catch { /* silencioso no polling */ }
  finally { verificandoPix.value = false }
}
async function verificarPixAgora() { await consultarPix(true) }

async function onPixPago() {
  pararPollingPix()
  pixStatus.value = 'pago'
  try { await imprimirRomaneio(pixVendaId.value) } catch { /* segue */ }
  notif.ok('Pix confirmado! Entrega liberada.')
}

async function copiarPix() {
  const txt = pixMetodo.value === 'Cartao' ? pixUrl.value : pixCopiaCola.value
  try { await navigator.clipboard.writeText(txt); notif.ok(pixMetodo.value === 'Cartao' ? 'Link copiado.' : 'Código Pix copiado.') }
  catch { notif.aviso('Copie manualmente.') }
}

const enviandoWhats = ref(false)
// Envia pelo WhatsApp OFICIAL da loja (Cloud API). Se falhar (ex.: janela 24h
// fechada), cai pro WhatsApp manual (abre o app com a mensagem pronta).
async function enviarPixWhatsApp() {
  if (!pixVendaId.value) return
  enviandoWhats.value = true
  try {
    await api.post(`/pagamentos/venda/${pixVendaId.value}/enviar-whatsapp`)
    notif.ok('Enviado pelo WhatsApp da loja!')
  } catch (e: any) {
    notif.aviso((e?.response?.data?.mensagem ?? 'Não enviou pela loja.') + ' Abrindo WhatsApp manual…')
    enviarWhatsAppManual()
  } finally { enviandoWhats.value = false }
}
function enviarWhatsAppManual() {
  const tel = (entregaTelefone.value || '').replace(/\D/g, '')
  const txt = pixMetodo.value === 'Cartao'
    ? `Olá! Pague seu pedido pelo link: ${pixUrl.value}`
    : `Olá! Pague seu pedido R$ ${fmt(pixValor.value)} via Pix (copia e cola):\n${pixCopiaCola.value}`
  const base = tel.length >= 10 ? `https://wa.me/55${tel}?text=` : `https://wa.me/?text=`
  window.open(base + encodeURIComponent(txt), '_blank')
}

function fecharPix() {
  pararPollingPix()
  pixDialog.value = false
  const pago = pixStatus.value === 'pago'
  const tinhaCobranca = !!pixVendaId.value
  const manual = pixManual.value
  pixVendaId.value = ''; pixCopiaCola.value = ''; pixUrl.value = ''; pixQrImage.value = null
  pixManual.value = false
  if (pago) novaVenda()
  else if (tinhaCobranca) {
    // A cobrança segue aberta: o servidor confirma sozinho quando a cliente pagar.
    // Libera o caixa p/ a próxima venda; o acompanhamento fica em Caixa → Entregas.
    novaVenda()
    notif.ok(manual
      ? 'Link enviado. Quando a cliente pagar, confirme em Caixa → Entregas.'
      : 'Cobrança enviada. Quando a cliente pagar, aparece em Caixa → Entregas.')
  }
}

// O que o cliente paga = produtos (total, fiscal) + taxa de entrega.
const valorAReceber = computed(() => total.value + (ehEntrega.value ? (taxaEntrega.value || 0) : 0))

const totalPago = computed(() => pagamentos.value.reduce((s, p) => s + (p.valor ?? 0), 0))
const troco = computed(() => Math.max(0, totalPago.value - valorAReceber.value))
const podeFinalizarVenda = computed(() =>
  itens.value.length > 0 && totalPago.value >= valorAReceber.value && valorAReceber.value > 0)

const statusPagamentoClass = computed(() => {
  if (!pagamentos.value.length) return 'pdv-status--neutro'
  if (troco.value > 0) return 'pdv-status--troco'
  if (totalPago.value >= valorAReceber.value && valorAReceber.value > 0) return 'pdv-status--ok'
  return 'pdv-status--falta'
})

// ── Formas de pagamento ───────────────────────────────────────────
const formasPagamento = [
  { tipo: 'Dinheiro',  label: 'Dinheiro',  icon: 'mdi-cash',                     key: 'F4', cor: '#2e7d32' },
  { tipo: 'Pix',       label: 'Pix',        icon: 'mdi-qrcode',                   key: 'F6', cor: '#00897b' },
  { tipo: 'Crédito',   label: 'Crédito',    icon: 'mdi-credit-card-outline',      key: 'F7', cor: '#3949ab' },
  { tipo: 'Débito',    label: 'Débito',     icon: 'mdi-credit-card-chip-outline', key: 'F8', cor: '#1e88e5' },
  { tipo: 'Crediário', label: 'Crediário / Recebido', icon: 'mdi-account-credit-card-outline', key: '', cor: '#8e24aa' },
]

// De-para: rótulo exibido no PDV → valor do enum FormaPagamento no backend
const mapaFormaPagamento: Record<string, string> = {
  'Dinheiro': 'Dinheiro',
  'Pix': 'Pix',
  'Crédito': 'CartaoCredito',
  'Débito': 'CartaoDebito',
  'Crediário': 'Crediario',
}

// ── Atalhos ───────────────────────────────────────────────────────
const atalhos = [
  { key: 'Enter',  descricao: 'Buscar produto pelo código' },
  { key: 'N * cód', descricao: 'Multiplicar quantidade (ex.: 3*7891234 lança 3 un.)' },
  { key: 'F1',     descricao: 'Abrir/fechar lista de atalhos' },
  { key: 'F2',     descricao: 'Focar no campo de desconto' },
  { key: 'F3',     descricao: 'Focar na busca de cliente' },
  { key: 'F4',     descricao: 'Adicionar/remover pagamento Dinheiro' },
  { key: 'F5',     descricao: 'Dinheiro exato (preenche o total)' },
  { key: 'F6',     descricao: 'Adicionar/remover pagamento Pix' },
  { key: 'F7',     descricao: 'Adicionar/remover pagamento Crédito' },
  { key: 'F8',     descricao: 'Adicionar/remover pagamento Débito' },
  { key: 'F9',     descricao: 'Focar no campo CPF/CNPJ do consumidor' },
  { key: 'F10',    descricao: 'Finalizar venda' },
  { key: '↑ / ↓',  descricao: 'Navegar entre itens da venda' },
  { key: 'Delete', descricao: 'Remover item selecionado' },
  { key: '+ / −',  descricao: 'Aumentar / diminuir quantidade do item selecionado' },
  { key: 'Ctrl+E', descricao: 'Colocar venda em espera' },
  { key: 'Ctrl+L', descricao: 'Abrir lista de vendas em espera' },
  { key: 'Ctrl+P', descricao: 'Reimprimir último cupom (2ª via)' },
  { key: 'Ctrl+M', descricao: 'Sangria / Reforço de caixa' },
  { key: 'ESC',    descricao: 'Cancelar venda / fechar diálogo' },
]

// ── Utilitários ───────────────────────────────────────────────────
function fmt(v: number) {
  return (v ?? 0).toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
}

function recalcular(i: number) {
  const item = itens.value[i]
  // Por peso: quantidade em KG (aceita decimais). Unidade: mínimo 1.
  const min = item.porPeso ? 0.001 : 1
  item.quantidade = Math.max(min, Number(item.quantidade) || min)
  // Arredonda a linha para 2 casas (igual ao backend/NFC-e) para a soma bater.
  item.total = Math.max(0, Math.round((item.quantidade * item.precoUnitario - item.desconto) * 100) / 100)
}

function ajustarQtd(idx: number, delta: number) {
  const item = itens.value[idx]
  // Item por peso anda de 100g (0,1 KG); unitário anda de 1 em 1.
  const passo = item.porPeso ? delta * 0.1 : delta
  const min = item.porPeso ? 0.001 : 1
  item.quantidade = Math.max(min, Math.round((item.quantidade + passo) * 1000) / 1000)
  recalcular(idx)
}

function removerItem(idx: number) {
  itens.value.splice(idx, 1)
  if (itemSelecionado.value !== null && itemSelecionado.value >= itens.value.length)
    itemSelecionado.value = itens.value.length - 1
}

function sincrDesconto(origem: 'reais' | 'pct') {
  if (origem === 'reais') {
    desconto.value = descontoReais.value
    descontoPct.value = subtotal.value > 0
      ? parseFloat(((descontoReais.value / subtotal.value) * 100).toFixed(1))
      : 0
  } else {
    descontoReais.value = parseFloat(((descontoPct.value / 100) * subtotal.value).toFixed(2))
    desconto.value = descontoReais.value
  }
}

function selecionarFormaPagamento(tipo: string) {
  const idx = pagamentos.value.findIndex(p => p.tipo === tipo)
  if (idx >= 0) { pagamentos.value.splice(idx, 1); return }

  // Cartão: abre o diálogo para o caixa escolher a bandeira (a taxa fica por trás)
  if ((tipo === 'Crédito' || tipo === 'Débito') && operadoras.value.length) {
    cartaoTipo.value = tipo
    cartaoBandeiraSel.value = opcoesCartao.value[0] ?? null
    cartaoParcelas.value = 1
    dialogCartao.value = true
    return
  }

  // Crediário: exige cliente e abre o diálogo de parcelas/entrada.
  if (tipo === 'Crediário') {
    if (!clienteId.value) {
      notif.aviso('Selecione um cliente para vender no crediário.')
      return
    }
    crediarioParcelas.value = 2
    crediarioEntrada.value = 0
    dialogCrediario.value = true
    return
  }

  const restante = Math.max(0, total.value - totalPago.value)
  pagamentos.value.push({ tipo, valor: restante || total.value })
}

// ── Crediário ─────────────────────────────────────────────────────
const dialogCrediario = ref(false)
const crediarioParcelas = ref(2)
const crediarioEntrada = ref(0)
// Base do crediário = valor restante da venda (o que ainda falta pagar).
const crediarioValorBase = computed(() => Math.max(0, total.value - totalPago.value) || total.value)
const crediarioValor = computed(() => crediarioValorBase.value)
const crediarioValorParcela = computed(() => {
  const financiado = Math.max(0, crediarioValorBase.value - (crediarioEntrada.value || 0))
  const n = Math.max(1, crediarioParcelas.value || 1)
  return Math.round(financiado / n * 100) / 100
})
const clienteSelecionadoNome = computed(() =>
  clientes.value.find(c => c.id === clienteId.value)?.nome ?? '')

// Ao selecionar um cliente, preenche automaticamente o CPF/CNPJ na nota
// com o documento cadastrado do cliente. Busca o detalhe por ID para não
// depender do item da lista (que o autocomplete pode substituir na seleção).
watch(clienteId, async (id) => {
  // Reseta o cashback a cada troca de cliente e busca o saldo do novo.
  cashbackInfo.value = null
  usarCashback.value = false
  if (!id) return
  try {
    const r = await api.get<CashbackInfo>('/clube/resgate-info', {
      params: { empresaId: auth.empresaId, clienteId: id },
    })
    if (clienteId.value === id) cashbackInfo.value = r.data
  } catch { /* clube pode não estar configurado; ignora */ }

  let doc = String((clientes.value.find(x => x.id === id) as any)?.cpfCnpj ?? '').replace(/\D/g, '')
  if (!doc) {
    try {
      const r = await api.get(`/clientes/${id}`)
      doc = String(r.data?.cpfCnpj ?? '').replace(/\D/g, '')
    } catch { /* ignora */ }
  }
  if (!doc) return
  if (doc.length > 11) {
    tipoDocConsumidor.value = 'cnpj'
    cpfConsumidor.value = maskCnpj(doc)
  } else {
    tipoDocConsumidor.value = 'cpf'
    cpfConsumidor.value = formatarCpf(doc)
  }
})

function confirmarCrediario() {
  if (!(crediarioParcelas.value >= 1)) { notif.aviso('Informe o número de parcelas.'); return }
  if (crediarioEntrada.value >= crediarioValorBase.value) {
    notif.aviso('A entrada não pode ser maior ou igual ao valor.'); return
  }
  pagamentos.value.push({
    tipo: 'Crediário', valor: crediarioValorBase.value,
    crediarioParcelas: crediarioParcelas.value,
    crediarioEntrada: crediarioEntrada.value || 0,
  })
  dialogCrediario.value = false
}

// Maquininha por trás da bandeira escolhida (usada só para o cálculo interno).
const cartaoOperadora = computed(() =>
  operadoras.value.find(o => o.id === cartaoBandeiraSel.value?.operadoraId) ?? null)
const cartaoValor = computed(() => Math.max(0, total.value - totalPago.value) || total.value)
const cartaoTaxa = computed(() => {
  const o = cartaoOperadora.value
  if (!o) return 0
  if (cartaoTipo.value === 'Débito') return o.taxaDebito
  return cartaoParcelas.value >= 2 ? o.taxaCreditoParcelado : o.taxaCreditoVista
})
const cartaoLiquido = computed(() =>
  Math.round(cartaoValor.value * (1 - cartaoTaxa.value / 100) * 100) / 100)

function confirmarCartao() {
  const sel = cartaoBandeiraSel.value
  const o = cartaoOperadora.value
  if (!sel || !o) { notif.aviso('Escolha a bandeira do cartão.'); return }
  pagamentos.value.push({
    tipo: cartaoTipo.value, valor: cartaoValor.value,
    // operadoraId vai por trás (taxa/recebível); o caixa vê apenas a bandeira.
    operadoraId: o.id, operadoraNome: sel.label,
    parcelas: cartaoTipo.value === 'Crédito' ? cartaoParcelas.value : 1,
    taxa: cartaoTaxa.value, liquido: cartaoLiquido.value,
  })
  dialogCartao.value = false
}

function dinheiroExato() {
  const din = pagamentos.value.find(p => p.tipo === 'Dinheiro')
  if (din) din.valor = total.value
}

function onInputDoc(e: Event) {
  const raw = (e.target as HTMLInputElement).value
  cpfConsumidor.value = tipoDocConsumidor.value === 'cpf' ? formatarCpf(raw) : maskCnpj(raw)
}

const baseDescontoItem = computed(() => {
  if (itemSelecionado.value === null) return 0
  const it = itens.value[itemSelecionado.value]
  return it ? it.precoUnitario * it.quantidade : 0
})

function sincrDescontoItem(origem: 'reais' | 'pct') {
  const base = baseDescontoItem.value
  if (origem === 'reais') {
    descontoItemPctTemp.value = base > 0
      ? parseFloat(((descontoItemTemp.value / base) * 100).toFixed(1)) : 0
  } else {
    descontoItemTemp.value = parseFloat(((descontoItemPctTemp.value / 100) * base).toFixed(2))
  }
}

function abrirDescontoItem(i: number) {
  itemSelecionado.value = i
  const it = itens.value[i]
  descontoItemTemp.value = it?.desconto || 0
  const base = it ? it.precoUnitario * it.quantidade : 0
  descontoItemPctTemp.value = base > 0
    ? parseFloat(((descontoItemTemp.value / base) * 100).toFixed(1)) : 0
  dialogDescontoItem.value = true
}

function aplicarDescontoItem() {
  if (itemSelecionado.value !== null) {
    const item = itens.value[itemSelecionado.value]
    item.desconto = Math.min(descontoItemTemp.value, item.precoUnitario * item.quantidade)
    recalcular(itemSelecionado.value)
  }
  dialogDescontoItem.value = false
}

// ── Busca de produto ──────────────────────────────────────────────
/**
 * Configuração da balança — deve espelhar Estoque › Balança.
 * A balança imprime um EAN-13 = [id pesável][PLU][valor][check].
 * Padrão da loja: id=2, PLU com 4 dígitos, valor com 7 dígitos = preço total em centavos.
 */
const BALANCA = { idPesavel: '2', tamanhoPlu: 4, tipoInformacao: 'PrecoTotal' as 'PrecoTotal' | 'Peso' }

/** Interpreta um código de balança; devolve null se não for de peso variável. */
function parseCodigoBalanca(codigo: string): { plu: number; valor: number } | null {
  if (!/^\d{13}$/.test(codigo) || codigo[0] !== BALANCA.idPesavel) return null
  const iniValor = 1 + BALANCA.tamanhoPlu
  const plu = parseInt(codigo.slice(1, iniValor), 10)
  const valor = parseInt(codigo.slice(iniValor, 12), 10)  // centavos (PrecoTotal) ou gramas (Peso)
  return Number.isFinite(plu) && plu > 0 ? { plu, valor } : null
}

async function buscarProduto() {
  let codigo = codigoDigitado.value.trim()
  if (!codigo) { inputCodigo.value?.focus(); return }
  // Multiplicador de quantidade: "3*codigo" ou "3x codigo" lança 3 unidades.
  let multiplicador = 1
  const mult = codigo.match(/^(\d+)\s*[*xX]\s*(.+)$/)
  if (mult) { multiplicador = Math.max(1, parseInt(mult[1], 10)); codigo = mult[2].trim() }
  const bal = parseCodigoBalanca(codigo)
  try {
    const res = await api.get<Produto[]>('/produtos/buscar', {
      params: { q: bal ? String(bal.plu) : codigo, empresaId: auth.empresaId }
    })
    let lista = res.data
    // Código de balança: casa pelo PLU exato para não confundir com produtos
    // cujo código/EAN apenas contenha esses dígitos.
    if (bal) {
      const exato = lista.filter(p => p.codigoPlu === bal.plu)
      if (exato.length) lista = exato
    }
    if (lista.length === 1) {
      if (bal) adicionarProdutoBalanca(lista[0], bal)
      else adicionarProduto(lista[0], multiplicador)
    } else if (lista.length > 1) {
      produtosBusca.value = lista
      dialogProdutos.value = true
    } else {
      notif.aviso(bal
        ? `Produto da balança (PLU ${bal.plu}) não está cadastrado.`
        : 'Produto não encontrado.')
    }
  } catch { /* interceptor exibiu */ }
  finally { codigoDigitado.value = '' }
}

/**
 * Adiciona um item lido da etiqueta da balança. Em 'PrecoTotal' o valor do
 * código é o total em R$ (o peso é derivado do preço/kg cadastrado); em 'Peso'
 * o valor é o peso em gramas e o total é calculado pelo preço/kg.
 */
function adicionarProdutoBalanca(p: Produto, bal: { plu: number; valor: number }) {
  dialogProdutos.value = false
  let qtdKg: number, total: number
  if (BALANCA.tipoInformacao === 'Peso') {
    qtdKg = Math.round(bal.valor) / 1000
    total = Math.round(qtdKg * p.precoVenda * 100) / 100
  } else {
    total = Math.round(bal.valor) / 100                                   // total da etiqueta manda
    qtdKg = p.precoVenda > 0 ? Math.round(total / p.precoVenda * 1000) / 1000 : 1
  }
  // Desconto promocional (por KG) sobre a quantidade pesada.
  const desc = Math.round(descontoUnitPromo(p.id, p.precoVenda) * qtdKg * 100) / 100
  total = Math.round((total - desc) * 100) / 100
  itens.value.push({
    produtoId: p.id, descricao: p.descricao, codigo: p.codigo,
    precoUnitario: p.precoVenda, quantidade: qtdKg,
    total, unidade: p.unidadeSigla || 'KG', desconto: desc, porPeso: true,
  })
  itemSelecionado.value = itens.value.length - 1
  nextTick(() => inputCodigo.value?.focus())
}

/** Produto vendido por peso (preço por KG): a quantidade é informada em gramas. */
function ehPorPeso(p: { vendidoFracionado?: boolean; unidadeSigla?: string }) {
  return p.vendidoFracionado === true || (p.unidadeSigla || '').toUpperCase() === 'KG'
}

function adicionarProduto(p: Produto, qtd = 1) {
  dialogProdutos.value = false
  // Produto por peso → abre o diálogo de gramas em vez de somar 1 unidade
  if (ehPorPeso(p)) { abrirPeso(p); return }

  const q = Math.max(1, Math.floor(qtd) || 1)
  const existe = itens.value.find(i => i.produtoId === p.id)
  if (existe) {
    // Mantém o desconto POR UNIDADE já aplicado (promoção ou manual) ao somar quantidade.
    const porUnidade = existe.quantidade > 0 ? existe.desconto / existe.quantidade : 0
    existe.quantidade += q
    existe.desconto = Math.round(porUnidade * existe.quantidade * 100) / 100
    existe.total = Math.round((existe.quantidade * existe.precoUnitario - existe.desconto) * 100) / 100
  } else {
    const desc = Math.round(descontoUnitPromo(p.id, p.precoVenda) * q * 100) / 100
    itens.value.push({
      produtoId: p.id, descricao: p.descricao, codigo: p.codigo,
      precoUnitario: p.precoVenda, quantidade: q,
      total: Math.round((q * p.precoVenda - desc) * 100) / 100, unidade: p.unidadeSigla, desconto: desc
    })
    itemSelecionado.value = itens.value.length - 1
  }
  nextTick(() => inputCodigo.value?.focus())
}

// ── Venda por peso (gramas) ───────────────────────────────────────
const dialogPeso = ref(false)
const produtoPeso = ref<Produto | null>(null)
const gramas = ref<number>(0)
const precoPor100g = computed(() =>
  produtoPeso.value ? Math.round(produtoPeso.value.precoVenda / 10 * 100) / 100 : 0)
const totalPeso = computed(() =>
  produtoPeso.value ? Math.round((gramas.value / 1000) * produtoPeso.value.precoVenda * 100) / 100 : 0)

function abrirPeso(p: Produto) {
  produtoPeso.value = p
  gramas.value = 0
  dialogPeso.value = true
  nextTick(() => inputGramas.value?.focus?.())
}

function confirmarPeso() {
  const p = produtoPeso.value
  const g = Number(gramas.value)
  if (!p || !(g > 0)) { notif.aviso('Informe o peso em gramas.'); return }
  const qtdKg = Math.round((g / 1000) * 1000) / 1000   // KG com 3 casas
  const desc = Math.round(descontoUnitPromo(p.id, p.precoVenda) * qtdKg * 100) / 100
  itens.value.push({
    produtoId: p.id, descricao: p.descricao, codigo: p.codigo,
    precoUnitario: p.precoVenda, quantidade: qtdKg,
    total: Math.round((qtdKg * p.precoVenda - desc) * 100) / 100,
    unidade: p.unidadeSigla || 'KG', desconto: desc, porPeso: true,
  })
  itemSelecionado.value = itens.value.length - 1
  dialogPeso.value = false
  nextTick(() => inputCodigo.value?.focus())
}

// ── Cliente ───────────────────────────────────────────────────────
async function pesquisarCliente(q: string) {
  if (!q || q.length < 2) return
  buscandoCliente.value = true
  try {
    const res = await api.get<Cliente[]>('/clientes/buscar', {
      params: { q, empresaId: auth.empresaId }
    })
    clientes.value = res.data
  } finally { buscandoCliente.value = false }
}

// Tab/Enter na busca: seleciona o primeiro resultado sem precisar clicar.
// Não impede o Tab de seguir para o próximo campo (fluxo natural do caixa).
function selecionarPrimeiroCliente() {
  if (!clienteId.value && clientes.value.length > 0) {
    clienteId.value = clientes.value[0].id
    buscaCliente.value = ''
  }
}

// Subtítulo do resultado da busca: mostra telefone e/ou CPF para diferenciar homônimos.
function clienteSubtitulo(c: Cliente): string {
  const partes: string[] = []
  const tel = c.celular || c.telefone
  if (tel) partes.push('📱 ' + mascararTelefone(String(tel)))
  if (c.cpfCnpj) partes.push('CPF ' + formatarCpfCnpj(String(c.cpfCnpj)))
  return partes.join('  ·  ')
}

// Máscara de telefone BR: (00) 0000-0000 ou (00) 00000-0000
function mascararTelefone(v: string): string {
  const d = String(v ?? '').replace(/\D/g, '').slice(0, 11)
  if (d.length <= 2) return d.length ? `(${d}` : ''
  if (d.length <= 6) return `(${d.slice(0, 2)}) ${d.slice(2)}`
  if (d.length <= 10) return `(${d.slice(0, 2)}) ${d.slice(2, 6)}-${d.slice(6)}`
  return `(${d.slice(0, 2)}) ${d.slice(2, 7)}-${d.slice(7)}`
}

// ── Cadastro rápido de cliente (nome + telefone) ──────────────────
const dialogNovoCliente = ref(false)
const inputNovoTel = ref()
const ncNome = ref('')
const ncTelefone = ref('')
const ncCpf = ref('')
const ncNascimento = ref('')
const salvandoCliente = ref(false)
const telefoneOk = computed(() => ncTelefone.value.replace(/\D/g, '').length >= 10)

function focarTelefone() { inputNovoTel.value?.focus?.() }

/** Abre o dialog de cadastro já com o nome digitado. */
function cadastrarClienteRapido(nome: string) {
  ncNome.value = nome
  ncTelefone.value = ''
  ncCpf.value = ''
  ncNascimento.value = ''
  dialogNovoCliente.value = true
}

async function salvarNovoCliente() {
  const nome = ncNome.value.trim()
  if (!nome || !telefoneOk.value) return
  salvandoCliente.value = true
  try {
    const telefone = ncTelefone.value.replace(/\D/g, '')
    const doc = ncCpf.value.replace(/\D/g, '')
    const r = await api.post('/clientes', {
      empresaId: auth.empresaId,
      nome,
      tipoPessoa: doc.length === 14 ? 'Juridica' : 'Fisica',
      telefone,
      cpfCnpj: doc || null,
      dataNascimento: ncNascimento.value || null,
      localEstoqueId: sessaoAtual.value?.localEstoqueId ?? auth.lojaAtualId ?? null,
    }, { _quiet: true })
    const novo: Cliente = { id: r.data.id ?? r.data, nome, telefone, cpfCnpj: doc || null }
    clientes.value = [novo, ...clientes.value]
    clienteId.value = novo.id
    buscaCliente.value = ''
    dialogNovoCliente.value = false
    notif.ok(`Cliente "${nome}" cadastrado e selecionado.`)
  } catch (e: any) {
    // Já tem cadastro (mesmo telefone/nascimento ou CPF): usa o existente na venda.
    const dup = e?.response?.status === 409 ? e.response.data?.duplicado : null
    if (dup) {
      clientes.value = [dup, ...clientes.value.filter(c => c.id !== dup.id)]
      clienteId.value = dup.id
      buscaCliente.value = ''
      dialogNovoCliente.value = false
      notif.ok(`${dup.nome} já tinha cadastro e foi selecionado na venda.`)
      return
    }
    notif.erro(e?.response?.data?.mensagem ?? e?.response?.data?.title ?? 'Erro ao cadastrar cliente.')
  } finally { salvandoCliente.value = false }
}

// ── Sorteio (cupom por compra) ────────────────────────────────────
const dialogSorteio = ref(false)
const sorteioAtivo = ref<any>(null)
const scNome = ref('')
const scTelefone = ref('')
const scNascimento = ref('')
const scCpf = ref('')
const scClienteId = ref<string | null>(null)
const scVendaId = ref('')
const scValor = ref(0)
const gerandoCupom = ref(false)
const sorteioPendente = ref(false)
// Números que o servidor já gerou sozinho na última venda (cliente identificado).
const numerosGerados = ref<any[]>([])
const scTelefoneOk = computed(() => scTelefone.value.replace(/\D/g, '').length >= 10)

// Mesma conta do backend (Promocao.NumerosDaSorte), só para exibir; quem vale é a API.
function numerosDaSorte(s: any, valor: number): number {
  const minimo = Number(s?.valorMinimoPedido || 0)
  if (valor < minimo) return 0
  return s?.cumulativo && minimo > 0 ? Math.floor(Math.round(valor * 100) / Math.round(minimo * 100)) : 1
}
const textoNumeros = (n: number) => n === 1 ? '1 número da sorte' : `${n} números da sorte`

function checarSorteio(vendaId: string, totalVenda: number) {
  // Elegíveis: sorteios cuja compra mínima foi atingida (pega o de maior faixa).
  const elegiveis = sorteios.value
    .filter(s => totalVenda >= Number(s.valorMinimoPedido || 0))
    .sort((a, b) => Number(b.valorMinimoPedido) - Number(a.valorMinimoPedido))
  if (!elegiveis.length) return
  sorteioAtivo.value = elegiveis[0]
  scVendaId.value = vendaId
  scValor.value = totalVenda
  // Prefill com o cliente da venda, se houver.
  scClienteId.value = clienteId.value
  const c = clientes.value.find(x => x.id === clienteId.value) as any
  scNome.value = c?.nome ?? clienteSelecionadoNome.value ?? ''
  scTelefone.value = c?.celular || c?.telefone ? mascararTelefone(String(c.celular || c.telefone)) : ''
  scNascimento.value = ''
  scCpf.value = (clientes.value.find(x => x.id === clienteId.value) as any)?.cpfCnpj
    ? formatarCpf(String((clientes.value.find(x => x.id === clienteId.value) as any).cpfCnpj)) : ''
  // Não abre agora (ficaria atrás do comprovante). Abre ao fechar o comprovante (Nova Venda).
  sorteioPendente.value = true
}

async function gerarCupomSorteio() {
  if (!sorteioAtivo.value || !scNome.value.trim() || !scTelefoneOk.value) return
  gerandoCupom.value = true
  try {
    const telefone = scTelefone.value.replace(/\D/g, '')
    let cid = scClienteId.value
    const doc = scCpf.value.replace(/\D/g, '')
    // Sem cliente vinculado → cadastra (nome + telefone + nascimento + CPF) na loja atual.
    if (!cid) {
      const rc = await api.post('/clientes', {
        empresaId: auth.empresaId, nome: scNome.value.trim(),
        tipoPessoa: doc.length === 14 ? 'Juridica' : 'Fisica',
        telefone, cpfCnpj: doc || null, dataNascimento: scNascimento.value || null,
        localEstoqueId: sessaoAtual.value?.localEstoqueId ?? auth.lojaAtualId ?? null,
      }, { _quiet: true }).catch((e: any) => {
        // Já tem cadastro: o número da sorte vai para ele.
        const dup = e?.response?.status === 409 ? e.response.data?.duplicado : null
        if (dup) return { data: dup }
        throw e
      })
      cid = rc.data.id ?? rc.data
    }
    const r = await api.post('/cupons-sorteio', {
      empresaId: auth.empresaId,
      promocaoId: sorteioAtivo.value.id,
      localEstoqueId: sessaoAtual.value?.localEstoqueId ?? auth.lojaAtualId ?? null,
      clienteId: cid,
      nomeCliente: scNome.value.trim(),
      telefone,
      vendaId: scVendaId.value,
      valorCompra: scValor.value,
    })
    imprimirCupomSorteio({
      numeros: r.data.numeros, premio: r.data.premio, texto: r.data.textoCupom,
      nome: scNome.value.trim(), telefone,
    })
    notif.ok(`${r.data.numeros.length === 1 ? 'Número' : 'Números'} ${r.data.numeros.join(', ')} para o sorteio "${r.data.premio}".`)
    dialogSorteio.value = false
  } catch (e: any) {
    notif.erro(e?.response?.data?.mensagem ?? 'Erro ao gerar o cupom do sorteio.')
  } finally { gerandoCupom.value = false }
}

// Imprime o cupom do sorteio na impressora térmica (via iframe oculto).
function imprimirCupomSorteio(c: { numeros: number[]; premio: string; texto?: string | null; nome: string; telefone: string }) {
  const esc = (t: string) => t.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
  const dt = new Date().toLocaleString('pt-BR')
  const html = `<!doctype html><html><head><meta charset="utf-8"><style>
    @page { size: 80mm auto; margin: 4mm; }
    * { font-family: 'Segoe UI', Arial, sans-serif; }
    body { width: 72mm; margin: 0; color: #000; }
    .c { text-align: center; }
    .num { font-size: 30px; font-weight: 800; letter-spacing: 1px; margin: 6px 0; }
    .premio { font-size: 15px; font-weight: 700; margin: 4px 0; }
    .lin { border-top: 1px dashed #000; margin: 8px 0; }
    .lbl { font-size: 11px; color: #333; }
    .val { font-size: 14px; font-weight: 600; }
    .small { font-size: 10px; color: #444; }
    .regras { font-size: 11px; white-space: pre-line; }
  </style></head><body>
    <div class="c premio">🎟️ CUPOM DE SORTEIO</div>
    <div class="c premio">${esc(c.premio)}</div>
    <div class="lin"></div>
    <div class="c lbl">${c.numeros.length === 1 ? 'Número da sorte' : c.numeros.length + ' números da sorte'}</div>
    ${c.numeros.map(n => `<div class="c num">${String(n).padStart(5, '0')}</div>`).join('')}
    <div class="lin"></div>
    <div class="lbl">Nome</div>
    <div class="val">${esc(c.nome)}</div>
    <div class="lbl" style="margin-top:4px">Telefone</div>
    <div class="val">${mascararTelefone(c.telefone)}</div>
    <div class="lin"></div>
    ${c.texto ? `<div class="regras">${esc(c.texto)}</div><div class="lin"></div>` : ''}
    <div class="c small">${dt}</div>
    <div class="c small">Boa sorte! Guarde este cupom.</div>
  </body></html>`
  const iframe = document.createElement('iframe')
  iframe.style.cssText = 'position:fixed;right:0;bottom:0;width:0;height:0;border:0;'
  document.body.appendChild(iframe)
  const doc = iframe.contentWindow?.document
  if (!doc) return
  doc.open(); doc.write(html); doc.close()
  iframe.onload = () => {
    setTimeout(() => {
      try { iframe.contentWindow?.focus(); iframe.contentWindow?.print() } catch { /* ignora */ }
      setTimeout(() => iframe.remove(), 60000)
    }, 200)
  }
}

// ── Finalizar ─────────────────────────────────────────────────────
async function finalizar() {
  if (finalizando.value || !podeFinalizarVenda.value) return
  finalizando.value = true
  try {
    const localEstoqueId = sessaoAtual.value?.localEstoqueId || localEstoqueIdCaixa.value
    if (!localEstoqueId) {
      notif.erro('Nenhum local de estoque vinculado ao caixa. Reabra o caixa selecionando o local.')
      finalizando.value = false
      return
    }
    const inicioRes = await api.post<{ id: string }>('/vendas/iniciar', {
      empresaId: auth.empresaId,
      // A venda pertence ao OPERADOR do caixa (mantém o fechamento correto);
      // o colaborador selecionado é o VENDEDOR (comissão/relatórios), livre.
      usuarioId: auth.usuario?.id,
      vendedorId: colaboradorId.value || auth.usuario?.id,
      localEstoqueId,
      clienteId: clienteId.value ?? null,
    })
    const vendaId = inicioRes.data.id

    for (let i = 0; i < itens.value.length; i++) {
      const item = itens.value[i]
      // Desconto do item = desconto manual + (desconto da promoção "menor valor", se for este item).
      // Enviado em REAIS (valor absoluto) para o backend aplicar exatamente esse valor —
      // evita divergência de arredondamento (tela x backend) que gerava "pagamento insuficiente".
      const descRs = Math.round((item.desconto + (i === promoItemIndex.value ? descontoPromo.value : 0)) * 100) / 100
      await api.post(`/vendas/${vendaId}/itens`, {
        produtoId: item.produtoId,
        quantidade: item.quantidade,
        precoUnitario: item.precoUnitario,
        descontoValor: descRs > 0 ? descRs : 0,
        // Total BRUTO do item (antes do desconto). Na balança vem da etiqueta; o backend
        // usa este total quando bate com preço×qty na faixa de arredondamento, eliminando
        // o "pagamento insuficiente" de 1 centavo em produtos por kg.
        totalInformado: Math.round((item.total + descRs) * 100) / 100,
      })
    }

    const docRaw = tipoDocConsumidor.value === 'cpf' ? cpfRaw(cpfConsumidor.value) : cnpjRaw(cpfConsumidor.value)
    const docValido = tipoDocConsumidor.value === 'cpf' ? docRaw.length === 11 : docRaw.length === 14

    const res = await api.post<{
      numero: string; total: number; troco: number
      notaFiscalId?: string; qrCode?: string; chaveAcesso?: string
      nfceAutorizada?: boolean; imprimirAutomatico?: boolean
      ehEntrega?: boolean
      sorteio?: any[]
    }>(`/vendas/${vendaId}/finalizar`, {
      pagamentos: pagamentos.value.map(p => ({
        forma: mapaFormaPagamento[p.tipo] ?? p.tipo,
        valor: p.valor,
        parcelas: p.parcelas ?? 1,
        operadoraCartaoId: p.operadoraId ?? null,
      })),
      cpfCnpjConsumidor: docValido ? docRaw : null,
      cashbackUsado: cashbackAplicado.value,
      // Entrega: taxa fora do fiscal + dados do cliente.
      ehEntrega: ehEntrega.value,
      taxaEntrega: ehEntrega.value ? (taxaEntrega.value || 0) : 0,
      entregaNome: ehEntrega.value ? (entregaNome.value || null) : null,
      entregaTelefone: ehEntrega.value ? (entregaTelefone.value || null) : null,
      entregaEndereco: ehEntrega.value ? (entregaEndereco.value || null) : null,
    })

    // Entrega: imprime o ROMANEIO (cupom não fiscal) para o entregador.
    const vendaEhEntrega = ehEntrega.value
    if (vendaEhEntrega) {
      try { await imprimirRomaneio(vendaId) } catch { /* segue mesmo se a impressão falhar */ }
    }

    // Crediário: abre o contrato (gera parcelas → contas a receber) vinculado à venda.
    const pagCrediario = pagamentos.value.find(p => p.tipo === 'Crediário')
    if (pagCrediario && clienteId.value) {
      try {
        await api.post('/crediario', {
          empresaId: auth.empresaId,
          clienteId: clienteId.value,
          usuarioId: colaboradorId.value || auth.usuario?.id,
          valorTotal: pagCrediario.valor,
          valorEntrada: pagCrediario.crediarioEntrada ?? 0,
          numeroParcelas: pagCrediario.crediarioParcelas ?? 1,
          taxaJurosMensal: 0,
          vendaId,
          localEstoqueId: auth.lojaAtualId,   // loja da venda → título nasce com a loja
        })
      } catch {
        notif.erro('Venda finalizada, mas houve erro ao abrir o crediário. Registre-o manualmente na tela Crediário.')
      }
    }

    ultimaVendaId.value = vendaId
    ultimaVendaNumero.value = res.data.numero
    persistirUltimaVenda()
    ultimaVendaTotal.value = res.data.total
    ultimaVendaTroco.value = res.data.troco
    ultimaVendaQrCode.value = res.data.qrCode ?? null
    ultimaVendaChave.value = res.data.chaveAcesso ?? null
    ultimaVendaAutorizada.value = res.data.nfceAutorizada ?? false
    dialogComprovante.value = true
    notif.ok(res.data.nfceAutorizada ? 'Venda finalizada! Cupom fiscal autorizado.' : 'Venda finalizada!')

    if (res.data.qrCode) {
      await nextTick()
      if (canvasQr.value)
        await QRCode.toCanvas(canvasQr.value, res.data.qrCode, { width: 160, margin: 1 })
    }

    // Impressão automática do cupom fiscal (DANFE NFC-e) ao finalizar, quando
    // a NFC-e foi autorizada e a config "Imprimir automaticamente" está ligada.
    if (res.data.nfceAutorizada && res.data.imprimirAutomatico) {
      imprimirComprovante()
    }

    // Sorteio: com cliente identificado o servidor já gerou os números; sem cliente, pede os dados.
    numerosGerados.value = res.data.sorteio ?? []
    if (!numerosGerados.value.length) checarSorteio(vendaId, res.data.total)
  } catch (e: any) {
    notif.erro(e.response?.data?.mensagem ?? 'Erro ao finalizar venda.')
  } finally {
    finalizando.value = false
  }
}

function novaVenda() {
  itens.value = []; pagamentos.value = []
  desconto.value = 0; descontoReais.value = 0; descontoPct.value = 0
  clienteId.value = null; cpfConsumidor.value = ''
  tipoDocConsumidor.value = 'cpf'; itemSelecionado.value = null
  ultimaVendaQrCode.value = null; ultimaVendaChave.value = null
  ehEntrega.value = false; taxaEntrega.value = 0
  entregaNome.value = ''; entregaTelefone.value = ''; entregaEndereco.value = ''
  entregaCep.value = ''; ultimoCepBuscado = ''
  dialogComprovante.value = false
  for (const g of numerosGerados.value)
    imprimirCupomSorteio({ numeros: g.numeros, premio: g.premio, texto: g.textoCupom, nome: g.nome, telefone: g.telefone ?? '' })
  numerosGerados.value = []
  // Se a venda gerou direito ao sorteio, abre agora o cupom (após fechar o comprovante).
  if (sorteioPendente.value) {
    sorteioPendente.value = false
    nextTick(() => { dialogSorteio.value = true })
    return
  }
  nextTick(() => inputCodigo.value?.focus())
}

function cancelar() {
  if (!itens.value.length) return
  if (confirm('Cancelar a venda atual?')) {
    itens.value = []; pagamentos.value = []
    desconto.value = 0; descontoReais.value = 0; descontoPct.value = 0
    itemSelecionado.value = null
    nextTick(() => inputCodigo.value?.focus())
  }
}

// ── Venda em espera (suspender/retomar) ───────────────────────────
interface VendaEspera {
  id: string; criadoEm: string; totalResumo: number
  itens: ItemVenda[]; clienteId: string | null; clienteNome: string
  colaboradorId: string; cpfConsumidor: string; tipoDocConsumidor: 'cpf' | 'cnpj'
  desconto: number; descontoReais: number; descontoPct: number
}
const dialogEspera = ref(false)
const vendasEmEspera = ref<VendaEspera[]>([])
const CHAVE_ESPERA = 'pdv_vendas_espera'

function carregarEspera() {
  try { vendasEmEspera.value = JSON.parse(localStorage.getItem(CHAVE_ESPERA) || '[]') }
  catch { vendasEmEspera.value = [] }
}
function persistirEspera() {
  try { localStorage.setItem(CHAVE_ESPERA, JSON.stringify(vendasEmEspera.value)) } catch { /* ignora */ }
}
function limparVendaAtual() {
  itens.value = []; pagamentos.value = []
  desconto.value = 0; descontoReais.value = 0; descontoPct.value = 0
  clienteId.value = null; cpfConsumidor.value = ''; tipoDocConsumidor.value = 'cpf'
  itemSelecionado.value = null
}
function suspenderVenda() {
  if (!itens.value.length) return
  vendasEmEspera.value.unshift({
    id: (crypto?.randomUUID?.() ?? String(Date.now())),
    criadoEm: new Date().toISOString(),
    totalResumo: total.value,
    itens: JSON.parse(JSON.stringify(itens.value)),
    clienteId: clienteId.value,
    clienteNome: clienteSelecionadoNome.value,
    colaboradorId: colaboradorId.value || '',
    cpfConsumidor: cpfConsumidor.value,
    tipoDocConsumidor: tipoDocConsumidor.value,
    desconto: desconto.value, descontoReais: descontoReais.value, descontoPct: descontoPct.value,
  })
  persistirEspera()
  limparVendaAtual()
  notif.ok('Venda colocada em espera.')
  nextTick(() => inputCodigo.value?.focus())
}
function retomarVenda(id: string) {
  const v = vendasEmEspera.value.find(x => x.id === id)
  if (!v) return
  // Se há venda em andamento, guarda-a antes de retomar (não perde nada).
  if (itens.value.length) suspenderVenda()
  itens.value = JSON.parse(JSON.stringify(v.itens))
  clienteId.value = v.clienteId
  if (v.clienteId) clientes.value = [{ id: v.clienteId, nome: v.clienteNome }, ...clientes.value]
  colaboradorId.value = v.colaboradorId || colaboradorId.value
  cpfConsumidor.value = v.cpfConsumidor
  tipoDocConsumidor.value = v.tipoDocConsumidor
  desconto.value = v.desconto; descontoReais.value = v.descontoReais; descontoPct.value = v.descontoPct
  itemSelecionado.value = itens.value.length ? 0 : null
  vendasEmEspera.value = vendasEmEspera.value.filter(x => x.id !== id)
  persistirEspera()
  dialogEspera.value = false
  nextTick(() => inputCodigo.value?.focus())
}
function descartarEspera(id: string) {
  if (!confirm('Descartar esta venda em espera?')) return
  vendasEmEspera.value = vendasEmEspera.value.filter(x => x.id !== id)
  persistirEspera()
}

// ── Reimprimir último cupom ───────────────────────────────────────
const CHAVE_ULTIMA = 'pdv_ultima_venda'
function persistirUltimaVenda() {
  try { localStorage.setItem(CHAVE_ULTIMA, JSON.stringify({ id: ultimaVendaId.value, numero: ultimaVendaNumero.value })) }
  catch { /* ignora */ }
}
function carregarUltimaVenda() {
  try {
    const u = JSON.parse(localStorage.getItem(CHAVE_ULTIMA) || 'null')
    if (u?.id) { ultimaVendaId.value = u.id; ultimaVendaNumero.value = u.numero ?? '' }
  } catch { /* ignora */ }
}
async function reimprimirUltimo() {
  if (!ultimaVendaId.value) { notif.aviso('Nenhuma venda recente neste caixa para reimprimir.'); return }
  try { await imprimirComprovante(); notif.ok(`2ª via do cupom Nº ${ultimaVendaNumero.value} enviada à impressora.`) }
  catch { notif.erro('Não foi possível reimprimir o cupom.') }
}

// ── Sangria / Reforço de caixa ────────────────────────────────────
const dialogCaixaMov = ref(false)
const caixaMovTipo = ref<'sangria' | 'reforco'>('sangria')
const caixaMovValor = ref<number | null>(null)
const caixaMovDescricao = ref('')
const salvandoCaixaMov = ref(false)
function abrirCaixaMov() {
  if (!sessaoAtual.value) { notif.aviso('Abra o caixa primeiro.'); return }
  caixaMovTipo.value = 'sangria'; caixaMovValor.value = null; caixaMovDescricao.value = ''
  dialogCaixaMov.value = true
}
async function confirmarCaixaMov() {
  const valor = Number(caixaMovValor.value)
  if (!sessaoAtual.value || !valor || valor <= 0) return
  if (sessaoAtual.value.id === 'dev') { notif.aviso('Caixa de teste — operação não registrada.'); dialogCaixaMov.value = false; return }
  salvandoCaixaMov.value = true
  try {
    const rota = caixaMovTipo.value === 'sangria' ? 'sangria' : 'suprimento'
    await api.post(`/caixa/sessoes/${sessaoAtual.value.id}/${rota}`, {
      valor, descricao: caixaMovDescricao.value || null,
    })
    notif.ok(caixaMovTipo.value === 'sangria'
      ? `Sangria de R$ ${fmt(valor)} registrada.`
      : `Reforço de R$ ${fmt(valor)} registrado.`)
    dialogCaixaMov.value = false
    nextTick(() => inputCodigo.value?.focus())
  } catch (e: any) {
    notif.erro(e?.response?.data?.mensagem ?? 'Erro ao registrar a movimentação de caixa.')
  } finally { salvandoCaixaMov.value = false }
}

async function imprimirComprovante() {
  if (!ultimaVendaId.value) return
  // Prioriza o DANFE NFC-e (cupom fiscal com QR Code). Se a venda não teve NFC-e
  // autorizada (ex.: crediário ou falha), cai para o cupom simples.
  let blob: Blob
  try {
    const res = await api.get(`/fiscal/recibo/venda/${ultimaVendaId.value}/nfce`, { responseType: 'blob' })
    blob = res.data
  } catch {
    const res = await api.get(`/fiscal/recibo/venda/${ultimaVendaId.value}`, { responseType: 'blob' })
    blob = res.data
  }
  imprimirPdfBlob(blob)
}

// Romaneio de entrega (cupom não fiscal) — imprime para o entregador.
async function imprimirRomaneio(vendaId: string) {
  const res = await api.get(`/fiscal/recibo/venda/${vendaId}/romaneio`, { responseType: 'blob' })
  imprimirPdfBlob(res.data)
}

// Envia o PDF direto para a impressão (impressora padrão do Windows) via iframe
// oculto — abre o diálogo de impressão já na impressora padrão, sem nova aba.
function imprimirPdfBlob(blob: Blob) {
  const url = URL.createObjectURL(blob)
  let iframe = document.getElementById('pdv-print-frame') as HTMLIFrameElement | null
  if (!iframe) {
    iframe = document.createElement('iframe')
    iframe.id = 'pdv-print-frame'
    iframe.style.cssText = 'position:fixed;right:0;bottom:0;width:0;height:0;border:0;'
    document.body.appendChild(iframe)
  }
  iframe.src = url
  iframe.onload = () => {
    setTimeout(() => {
      try { iframe!.contentWindow?.focus(); iframe!.contentWindow?.print() }
      catch { window.open(url, '_blank') }
      setTimeout(() => URL.revokeObjectURL(url), 60000)
    }, 300)
  }
}

// ── Scanner de câmera ─────────────────────────────────────────────
const dialogScanner = ref(false)
const videoScanner = ref<HTMLVideoElement | null>(null)
const inputFoto = ref<HTMLInputElement | null>(null)
const scannerStatus = ref('')
const usarFotoFallback = ref(false)
const cameras = ref<{ deviceId: string; label: string }[]>([])
const cameraAtual = ref('')
let zxingReader: BrowserMultiFormatReader | null = null
let scannerStream: MediaStream | null = null

async function abrirScanner() {
  dialogScanner.value = true
  usarFotoFallback.value = false
  scannerStatus.value = 'Iniciando câmera...'

  await nextTick()

  try {
    // Lista câmeras disponíveis
    const dispositivosCam = await BrowserMultiFormatReader.listVideoInputDevices()
    cameras.value = dispositivosCam.map(d => ({
      deviceId: d.deviceId,
      label: d.label || `Câmera ${d.deviceId.slice(0, 6)}`
    }))

    // Prefere câmera traseira no mobile
    const traseira = dispositivosCam.find(d =>
      /back|rear|traseira|environment/i.test(d.label)
    )
    cameraAtual.value = traseira?.deviceId ?? dispositivosCam[0]?.deviceId ?? ''

    await iniciarLeitura()
  } catch (e: any) {
    if (e?.name === 'NotAllowedError') {
      scannerStatus.value = 'Permissão de câmera negada.'
      usarFotoFallback.value = true
    } else {
      // Sem câmera acessível — usa fallback por foto
      usarFotoFallback.value = true
      scannerStatus.value = ''
    }
  }
}

async function iniciarLeitura() {
  if (!videoScanner.value) return
  scannerStatus.value = 'Aponte para o código de barras...'

  zxingReader = new BrowserMultiFormatReader()

  try {
    await zxingReader.decodeFromVideoDevice(
      cameraAtual.value || undefined,
      videoScanner.value,
      (result, err) => {
        if (result) {
          const codigo = result.getText()
          fecharScanner()
          codigoDigitado.value = codigo
          buscarProduto()
        }
        // NotFoundException é esperado entre frames — ignora silenciosamente
      }
    )
  } catch (e: any) {
    scannerStatus.value = 'Erro ao acessar câmera.'
    usarFotoFallback.value = true
  }
}

async function trocarCamera() {
  if (zxingReader) {
    BrowserMultiFormatReader.releaseAllStreams()
    zxingReader = null
  }
  await nextTick()
  await iniciarLeitura()
}

function fecharScanner() {
  dialogScanner.value = false
  if (zxingReader) {
    BrowserMultiFormatReader.releaseAllStreams()
    zxingReader = null
  }
  scannerStatus.value = ''
  nextTick(() => inputCodigo.value?.focus())
}

async function lerFoto(e: Event) {
  const file = (e.target as HTMLInputElement).files?.[0]
  if (!file) return

  // Usa BarcodeDetector nativo se disponível (Chrome Android)
  if ('BarcodeDetector' in window) {
    try {
      const bd = new (window as any).BarcodeDetector({
        formats: ['ean_13', 'ean_8', 'code_128', 'code_39', 'qr_code', 'upc_a']
      })
      const img = await createImageBitmap(file)
      const barcodes = await bd.detect(img)
      if (barcodes.length) {
        fecharScanner()
        codigoDigitado.value = barcodes[0].rawValue
        buscarProduto()
        return
      }
      notif.aviso('Código não detectado. Tente outra foto.')
    } catch { /* fallback para ZXing abaixo */ }
  }

  // Fallback: ZXing a partir de blob URL
  try {
    const url = URL.createObjectURL(file)
    const reader = new BrowserMultiFormatReader()
    const result = await reader.decodeFromImageUrl(url)
    URL.revokeObjectURL(url)
    fecharScanner()
    codigoDigitado.value = result.getText()
    buscarProduto()
  } catch {
    notif.aviso('Código não detectado. Tente outra foto mais nítida.')
  }
}

// ── Promoções ativas ───────────────────────────────────────────────
const todasPromocoes = ref<string[]>([])
const sorteios = ref<any[]>([])
const promoMenorValor = ref<any>(null)   // promo "menor valor ganha X%" aplicada automaticamente no carrinho
const promoIdx = ref(0)
const promoDismissed = ref(false)
const dialogOfertas = ref(false)
const promoAtiva = computed(() => todasPromocoes.value[promoIdx.value] ?? null)

let promoTimer: any = null
function iniciarRotacaoPromo() {
  clearInterval(promoTimer)
  promoIdx.value = 0
  if (todasPromocoes.value.length > 1) {
    promoTimer = setInterval(() => {
      promoIdx.value = (promoIdx.value + 1) % todasPromocoes.value.length
    }, 5000)
  }
}
function fecharPromo() {
  promoDismissed.value = true
  clearInterval(promoTimer)
}

async function carregarPromocoes() {
  try {
    // Lê as promoções ATIVAS do módulo Promoções (inclui as geradas pela regra
    // de validade). Não usa mais as artes da galeria de Marketing.
    const r = await api.get('/promocoes', {
      params: { empresaId: auth.empresaId, status: 'Ativa' }
    })
    const promos: any[] = r.data ?? []
    // Loja do PDV: caixa aberto → loja atual do usuário → loja fixa do usuário.
    const lojaCaixa = (sessaoAtual.value && sessaoAtual.value.id !== 'dev')
      ? sessaoAtual.value.localEstoqueId : null
    const loja = lojaCaixa ?? auth.lojaAtualId ?? auth.usuario?.localEstoqueId ?? null
    const norm = (v: any) => (v == null ? null : String(v).toLowerCase())
    const lojaN = norm(loja)
    // Promoção de loja específica só aparece na loja dela; "todas as lojas" sempre.
    const daLoja = promos.filter((p: any) => !p.localEstoqueId || (lojaN && norm(p.localEstoqueId) === lojaN))
    // Sorteios ativos desta loja (para o aviso e a geração do cupom).
    sorteios.value = daLoja.filter((p: any) => p.tipo === 'Sorteio')
    // Promoção "menor valor ganha X%" — aplicada automaticamente no carrinho.
    promoMenorValor.value = daLoja.find((p: any) => p.tipo === 'MenorValorDesconto') ?? null
    const nomes = daLoja.filter((p: any) => p.tipo !== 'Sorteio').map((p: any) => {
      const desc = p.tipoDesconto === 'ValorFixo'
        ? `R$ ${Number(p.desconto).toFixed(2)} OFF`
        : `${Number(p.desconto).toFixed(0)}% OFF`
      return `${p.nome} — ${desc}`
    })
    // Sorteio tem faixa fixa própria (abaixo), fora da rotação de ofertas.
    todasPromocoes.value = nomes
    iniciarRotacaoPromo()
  } catch { /* silencioso */ }
}

// ── Preço promocional automático no caixa ─────────────────────────
// Mapa produtoId → melhor preço promocional ativo (qualquer promoção Tipo=Desconto
// vigente desta loja: Produto/Categoria/Marca/Todos). Aplicado ao adicionar o item.
const precosPromo = ref<Map<string, number>>(new Map())
function lojaPdv(): string | null {
  const lojaCaixa = (sessaoAtual.value && sessaoAtual.value.id !== 'dev')
    ? sessaoAtual.value.localEstoqueId : null
  return lojaCaixa ?? auth.lojaAtualId ?? auth.usuario?.localEstoqueId ?? null
}
async function carregarPrecosPromo() {
  try {
    const r = await api.get('/promocoes/precos-ativos', {
      params: { empresaId: auth.empresaId, localEstoqueId: lojaPdv() || undefined }
    })
    const m = new Map<string, number>()
    for (const x of (r.data ?? []) as any[]) m.set(String(x.produtoId), Number(x.preco))
    precosPromo.value = m
  } catch { /* silencioso */ }
}
// Desconto por UNIDADE (ou por KG, p/ granel) a partir do preço promocional ativo.
function descontoUnitPromo(produtoId: string, precoUnit: number): number {
  const promo = precosPromo.value.get(String(produtoId))
  return (promo != null && promo < precoUnit) ? Math.round((precoUnit - promo) * 1000) / 1000 : 0
}

// ── Colaboradores ──────────────────────────────────────────────────
async function carregarColaboradores() {
  if (!auth.empresaId) return
  try {
    // /vendedores é liberado a qualquer usuário logado (Atendente inclusive);
    // /usuarios é restrito a Administrador e dava 403 → lista vazia no PDV.
    const res = await api.get<Colaborador[]>('/vendedores', { params: { empresaId: auth.empresaId } })
    colaboradores.value = res.data.filter(u => u.perfil !== 'Contador')
    colaboradorId.value = auth.usuario?.id ?? colaboradores.value[0]?.id ?? ''
  } catch { /* silencioso */ }
}

// ── Atalhos globais ────────────────────────────────────────────────
function onKeydown(e: KeyboardEvent) {
  const tag = (e.target as HTMLElement).tagName
  const emInput = ['INPUT', 'TEXTAREA'].includes(tag)

  // Atalhos com Ctrl (funcionam mesmo digitando no campo de código).
  if (e.ctrlKey && !e.altKey && !e.shiftKey && !e.metaKey) {
    switch (e.key.toLowerCase()) {
      case 'e': e.preventDefault(); suspenderVenda(); return          // Espera
      case 'l': e.preventDefault(); dialogEspera.value = true; return // Lista de espera
      case 'p': e.preventDefault(); reimprimirUltimo(); return        // imPrimir 2a via
      case 'm': e.preventDefault(); abrirCaixaMov(); return           // Movimentacao de caixa
    }
  }

  switch (e.key) {
    case 'F1':
      e.preventDefault()
      modalAtalhos.value = !modalAtalhos.value
      break
    case 'F2':
      e.preventDefault()
      inputDesconto.value?.focus()
      break
    case 'F3':
      e.preventDefault()
      inputCliente.value?.focus()
      break
    case 'F4':
      e.preventDefault()
      selecionarFormaPagamento('Dinheiro')
      break
    case 'F5':
      e.preventDefault()
      dinheiroExato()
      break
    case 'F6':
      e.preventDefault()
      selecionarFormaPagamento('Pix')
      break
    case 'F7':
      e.preventDefault()
      selecionarFormaPagamento('Crédito')
      break
    case 'F8':
      e.preventDefault()
      selecionarFormaPagamento('Débito')
      break
    case 'F9':
      e.preventDefault()
      inputCpf.value?.focus()
      break
    case 'F10':
      e.preventDefault()
      finalizar()
      break
    case 'Escape':
      if (modalAtalhos.value) { modalAtalhos.value = false; break }
      if (dialogProdutos.value) { dialogProdutos.value = false; break }
      if (!emInput) { e.preventDefault(); cancelar() }
      break
    case 'ArrowUp':
      if (!emInput && itens.value.length) {
        e.preventDefault()
        itemSelecionado.value = Math.max(0, (itemSelecionado.value ?? 0) - 1)
      }
      break
    case 'ArrowDown':
      if (!emInput && itens.value.length) {
        e.preventDefault()
        itemSelecionado.value = Math.min(itens.value.length - 1, (itemSelecionado.value ?? -1) + 1)
      }
      break
    case 'Delete':
      if (!emInput && itemSelecionado.value !== null) {
        e.preventDefault()
        removerItem(itemSelecionado.value)
      }
      break
    case '+':
      if (!emInput && itemSelecionado.value !== null) {
        e.preventDefault()
        ajustarQtd(itemSelecionado.value, 1)
      }
      break
    case '-':
      if (!emInput && itemSelecionado.value !== null) {
        e.preventDefault()
        ajustarQtd(itemSelecionado.value, -1)
      }
      break
  }
}

onMounted(async () => {
  atualizarHora()
  carregarEspera()
  carregarUltimaVenda()
  clockTimer = setInterval(atualizarHora, 30000)
  document.addEventListener('keydown', onKeydown, true)
  document.addEventListener('fullscreenchange', onFullscreenChange)
  // A sessão do caixa define a loja; carrega antes das promoções para o
  // filtro por loja funcionar (aviso de sorteio da loja certa).
  await verificarSessaoCaixa()
  await Promise.all([carregarColaboradores(), carregarPromocoes(), carregarPrecosPromo(), carregarOperadoras(), carregarRedeConfig()])
  await carregarPedidoWhatsApp()
})

const route = useRoute()
const router = useRouter()
// Carrega um pedido do WhatsApp no PDV (como entrega) para conferir e finalizar.
async function carregarPedidoWhatsApp() {
  const pedidoId = route.query.pedidoWa as string | undefined
  if (!pedidoId) return
  try {
    const { data: d } = await api.get(`/whatsapp/pedidos/${pedidoId}/para-pdv`)
    itens.value = (d.itens ?? []).map((i: any) => ({
      produtoId: i.produtoId, descricao: i.descricao, codigo: i.codigo || '',
      precoUnitario: i.precoUnitario, quantidade: i.quantidade,
      total: Math.round(i.precoUnitario * i.quantidade * 100) / 100,
      unidade: i.unidade || 'UN', desconto: 0, porPeso: !!i.porPeso,
    }))
    ehEntrega.value = d.tipoEntrega === 'Entrega' || !!d.enderecoEntrega
    entregaNome.value = d.nomeCliente || ''
    entregaTelefone.value = d.telefoneCliente || ''
    entregaEndereco.value = d.enderecoEntrega || ''
    notif.ok('Pedido do WhatsApp carregado — confira os itens e a taxa, depois finalize.')
  } catch (e: any) {
    notif.erro(e?.response?.data?.mensagem ?? 'Não foi possível carregar o pedido do WhatsApp.')
  } finally {
    // Limpa o parâmetro para um refresh não recarregar o pedido por cima.
    if (route.query.pedidoWa) router.replace({ path: '/pdv' }).catch(() => {})
  }
}

async function carregarOperadoras() {
  try {
    const r = await api.get('/financeiro/operadoras-cartao', { params: { empresaId: auth.empresaId } })
    operadoras.value = r.data ?? []
  } catch { operadoras.value = [] }
}
onUnmounted(() => {
  clearInterval(clockTimer)
  clearInterval(promoTimer)
  pararPollingPix()
  document.removeEventListener('keydown', onKeydown, true)
  document.removeEventListener('fullscreenchange', onFullscreenChange)
  if (zxingReader) BrowserMultiFormatReader.releaseAllStreams()
})
</script>

<style>
/* ══ SHELL ══════════════════════════════════════════════════════ */
.pdv-shell {
  display: flex;
  flex-direction: column;
  height: calc(100vh - 64px);
  background: #f1f5f9;
  margin: -16px;
  font-family: 'Inter', 'Roboto', sans-serif;
}

/* ══ TOPBAR ═════════════════════════════════════════════════════ */
.pdv-topbar {
  display: flex;
  align-items: center;
  gap: 16px;
  padding: 0 24px;
  height: 54px;
  background: linear-gradient(90deg, #0f172a 0%, #1e293b 100%);
  color: white;
  flex-shrink: 0;
  box-shadow: 0 2px 12px rgba(0,0,0,.25);
}
.pdv-topbar-left  { display: flex; align-items: center; flex-shrink: 0; gap: 10px; }
.pdv-topbar-center { flex: 1; max-width: 560px; margin: 0 auto; }
.pdv-topbar-right { display: flex; align-items: center; flex-shrink: 0; margin-left: auto; gap: 4px; }

.pdv-brand {
  display: flex; align-items: center; gap: 8px;
  padding-right: 16px;
  border-right: 1px solid rgba(255,255,255,.12);
}
.pdv-brand-name { font-weight: 700; font-size: 13px; letter-spacing: .04em; color: white; }

.pdv-search .v-field { background: rgba(255,255,255,.1) !important; border-radius: 8px !important; }
.pdv-search .v-field__outline { --v-field-border-color: rgba(255,255,255,.2) !important; }
.pdv-search input { color: white !important; font-size: 13px; }
.pdv-search input::placeholder { color: rgba(255,255,255,.4) !important; }
.pdv-search .v-field__prepend-inner .v-icon { color: rgba(255,255,255,.5) !important; }

.pdv-info-pill {
  display: flex; align-items: center; gap: 5px;
  padding: 4px 10px;
  border-radius: 20px;
  background: rgba(255,255,255,.07);
  font-size: 12px;
  color: rgba(255,255,255,.65);
  white-space: nowrap;
}

/* ══ BODY ═══════════════════════════════════════════════════════ */
.pdv-body {
  display: flex;
  flex: 1;
  overflow: hidden;
}

/* ══ COLUNA ITENS ═══════════════════════════════════════════════ */
.pdv-col-itens {
  flex: 1;
  display: flex;
  flex-direction: column;
  background: white;
  overflow: hidden;
}

/* Cabeçalho das colunas */
.pdv-col-header {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 0 20px;
  height: 36px;
  background: #f8fafc;
  border-bottom: 1px solid #e2e8f0;
  flex-shrink: 0;
}
.pdv-col-header span {
  font-size: 10px;
  font-weight: 700;
  letter-spacing: .06em;
  text-transform: uppercase;
  color: #94a3b8;
}
.pdv-ch-seq  { width: 28px; flex-shrink: 0; }
.pdv-ch-info { flex: 1; }
.pdv-ch-qtd  { width: 108px; text-align: center; flex-shrink: 0; }
.pdv-ch-tot  { min-width: 90px; text-align: right; flex-shrink: 0; }
.pdv-ch-del  { width: 28px; flex-shrink: 0; }

.pdv-itens-wrap {
  flex: 1;
  overflow-y: auto;
  position: relative;
}
.pdv-itens-wrap::-webkit-scrollbar { width: 5px; }
.pdv-itens-wrap::-webkit-scrollbar-track { background: transparent; }
.pdv-itens-wrap::-webkit-scrollbar-thumb { background: #e2e8f0; border-radius: 10px; }

.pdv-vazio {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  height: 100%;
  min-height: 300px;
}

.pdv-vazio-icon {
  width: 96px; height: 96px;
  border-radius: 24px;
  background: linear-gradient(135deg, #f1f5f9, #e2e8f0);
  display: flex; align-items: center; justify-content: center;
  margin-bottom: 20px;
}

.pdv-vazio-titulo {
  font-size: 16px; font-weight: 700; color: #64748b; margin-bottom: 6px;
}
.pdv-vazio-sub {
  font-size: 13px; color: #94a3b8; margin-bottom: 24px;
}

.pdv-hint-chips {
  display: flex; gap: 8px; flex-wrap: wrap; justify-content: center;
}
.pdv-hint-chip {
  display: flex; align-items: center; gap: 5px;
  padding: 4px 10px;
  border-radius: 8px;
  border: 1px solid #e2e8f0;
  font-size: 11px; color: #94a3b8;
}
.pdv-hint-chip kbd {
  font-size: 10px; background: #f1f5f9; border-radius: 4px;
  padding: 1px 5px; font-family: monospace; color: #64748b;
}

.pdv-itens-lista { padding: 0; }

/* ── Item individual ── */
.pdv-item {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 11px 20px;
  border-bottom: 1px solid #f1f5f9;
  cursor: pointer;
  transition: background .1s;
}
.pdv-item:hover { background: #f8fafc; }
.pdv-item--selected {
  background: #eff6ff !important;
  border-left: 3px solid #3b82f6;
  padding-left: 17px;
}

.pdv-item-seq {
  width: 28px; height: 28px;
  border-radius: 8px;
  background: #f1f5f9;
  display: flex; align-items: center; justify-content: center;
  font-size: 11px; font-weight: 700; color: #64748b;
  flex-shrink: 0;
}
.pdv-item--selected .pdv-item-seq { background: #3b82f6; color: white; border-radius: 8px; }

.pdv-item-info { flex: 1; min-width: 0; }
.pdv-item-nome {
  font-size: 13.5px; font-weight: 600; color: #0f172a;
  white-space: nowrap; overflow: hidden; text-overflow: ellipsis;
  line-height: 1.3;
}
.pdv-item-detalhe {
  font-size: 11px; color: #94a3b8; margin-top: 2px;
  display: flex; align-items: center; gap: 4px;
}
.pdv-item-detalhe .sep { color: #cbd5e1; }

/* Qtd inline */
.pdv-item-qtd {
  display: flex;
  align-items: center;
  border: 1.5px solid #e2e8f0;
  border-radius: 8px;
  overflow: hidden;
  width: 108px;
  flex-shrink: 0;
}
.pdv-qtd-btn {
  width: 30px; height: 30px;
  background: #f8fafc;
  border: none; cursor: pointer;
  font-size: 16px; font-weight: 600;
  color: #64748b;
  transition: all .1s;
  display: flex; align-items: center; justify-content: center;
}
.pdv-qtd-btn:hover { background: #e2e8f0; color: #0f172a; }
.pdv-qtd-input {
  flex: 1;
  text-align: center;
  border: none;
  border-left: 1.5px solid #e2e8f0;
  border-right: 1.5px solid #e2e8f0;
  font-size: 13px; font-weight: 700; color: #0f172a;
  height: 30px;
  outline: none;
  background: white;
  min-width: 0;
}
.pdv-qtd-input::-webkit-inner-spin-button { display: none; }

.pdv-item-total {
  font-size: 14px; font-weight: 700; color: #0f172a;
  min-width: 90px; text-align: right; flex-shrink: 0;
}

.pdv-item-del {
  width: 28px; height: 28px;
  border: none; background: none;
  cursor: pointer; border-radius: 6px;
  color: #cbd5e1;
  display: flex; align-items: center; justify-content: center;
  transition: all .12s; flex-shrink: 0;
}
.pdv-item-del:hover { background: #fee2e2; color: #dc2626; }

.pdv-item-desc {
  width: 28px; height: 28px;
  border: none; background: none;
  cursor: pointer; border-radius: 6px;
  color: #cbd5e1;
  display: flex; align-items: center; justify-content: center;
  transition: all .12s; flex-shrink: 0;
}
.pdv-item-desc:hover { background: #fef3c7; color: #d97706; }
.pdv-item-desc.ativo { color: #d97706; background: #fef3c7; }

/* ── Totais ── */
.pdv-totais {
  border-top: 1px solid #e2e8f0;
  padding: 14px 20px;
  background: white;
  flex-shrink: 0;
}
.pdv-totais-linha {
  display: flex; justify-content: space-between;
  font-size: 12.5px; color: #64748b; margin-bottom: 4px;
}
.pdv-totais-total {
  display: flex; justify-content: space-between; align-items: center;
  margin-top: 8px; padding-top: 10px;
  border-top: 1.5px solid #e2e8f0;
}
.pdv-total-label {
  font-size: 11px; font-weight: 700; letter-spacing: .08em;
  text-transform: uppercase; color: #94a3b8;
}
.pdv-total-valor {
  font-size: 28px; font-weight: 800; color: #0f172a;
  letter-spacing: -.5px;
}

/* ══ COLUNA PAGAMENTO ════════════════════════════════════════════ */
.pdv-col-pag {
  width: 380px;
  flex-shrink: 0;
  background: #ffffff;
  border-left: 1px solid #e2e8f0;
  display: flex;
  flex-direction: column;
  overflow-y: auto;
  overflow-x: hidden;
}
.pdv-col-pag::-webkit-scrollbar { width: 4px; }
.pdv-col-pag::-webkit-scrollbar-track { background: transparent; }
.pdv-col-pag::-webkit-scrollbar-thumb { background: #e2e8f0; border-radius: 10px; }

.pdv-pag-section {
  padding: 16px 20px 0;
}

.pdv-pag-label {
  font-size: 10px; font-weight: 700; letter-spacing: .1em;
  text-transform: uppercase; color: #94a3b8;
  display: flex; align-items: center; margin-bottom: 8px;
}

/* Cashback do clube */
.pdv-cashback-box {
  border: 1px solid rgba(16,185,129,.35);
  background: rgba(16,185,129,.06);
  border-radius: 12px; padding: 10px 12px;
}
.pdv-cashback-box--on {
  border-color: rgba(16,185,129,.7);
  background: rgba(16,185,129,.12);
}
.pdv-cashback-titulo { font-size: 12px; font-weight: 700; color: #10b981; line-height: 1.1; }
.pdv-cashback-saldo { font-size: 12px; color: #cbd5e1; }
.pdv-cashback-hint { font-size: 11px; color: #94a3b8; margin-top: 6px; }
.pdv-cashback-hint--ok { color: #10b981; }

/* Formas de pagamento em grid */
.pdv-fps-grid {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 8px;
}
.pdv-fp-btn {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 5px;
  padding: 14px 6px;
  border-radius: 12px;
  border: 1.5px solid color-mix(in srgb, var(--fp-cor) 25%, #e2e8f0);
  border-top: 3px solid var(--fp-cor, #94a3b8);
  background: color-mix(in srgb, var(--fp-cor) 12%, white);
  color: color-mix(in srgb, var(--fp-cor) 55%, #334155);
  cursor: pointer;
  font-size: 11px; font-weight: 600;
  transition: all .15s;
  position: relative;
}
.pdv-fp-btn:hover {
  border-color: var(--fp-cor, #3b82f6);
  background: color-mix(in srgb, var(--fp-cor) 22%, white);
}
.pdv-fp-btn--ativo {
  border-color: var(--fp-cor, #2563eb);
  color: var(--fp-cor, #2563eb);
  background: #eef2ff;
  background: color-mix(in srgb, var(--fp-cor) 14%, white);
  box-shadow: inset 0 0 0 2px var(--fp-cor, #2563eb);
}
.pdv-kbd-fp {
  position: absolute; top: 5px; right: 7px;
  font-size: 9px; background: rgba(0,0,0,.07);
  border-radius: 3px; padding: 1px 4px;
  font-family: monospace; color: #94a3b8;
}
.pdv-fp-btn--ativo .pdv-kbd-fp {
  background: rgba(255,255,255,.25);
  color: rgba(255,255,255,.8);
}

/* Botão de ENTREGA — destaque colorido (laranja quando off, azul quando on) */
.pdv-entrega-btn {
  width: 100%;
  display: flex; align-items: center; gap: 10px;
  padding: 11px 14px; border-radius: 14px;
  border: 2px dashed #f59e0b;
  background: linear-gradient(135deg, #fff7ed, #ffedd5);
  color: #b45309; cursor: pointer; font-weight: 700;
  transition: all .15s ease;
}
.pdv-entrega-btn:hover { transform: translateY(-1px); filter: brightness(.98); }
.pdv-entrega-btn-txt { display: flex; flex-direction: column; align-items: flex-start; flex: 1; line-height: 1.12; }
.pdv-entrega-btn-titulo { font-size: 15px; font-weight: 800; letter-spacing: .02em; }
.pdv-entrega-btn-sub { font-size: 11px; font-weight: 500; opacity: .85; }
.pdv-entrega-btn--on {
  border-style: solid; border-color: #1d4ed8;
  background: linear-gradient(135deg, #2563eb, #1d4ed8);
  color: #fff; box-shadow: 0 4px 14px rgba(37,99,235,.35);
}
.pdv-entrega-box { margin-top: 10px; }
.pdv-cobrar-btn {
  white-space: normal;
  height: auto !important;
  min-height: 46px;
  font-size: 13px;
  font-weight: 700;
  line-height: 1.15;
}
.pdv-cobrar-btn :deep(.v-btn__content) { white-space: normal; }

.pdv-pag-forma-label {
  font-size: 12px; color: #64748b;
  flex: 0 0 120px;               /* largura fixa: não espreme o campo do valor */
  display: flex; flex-wrap: wrap; align-items: center;
  line-height: 1.2;
}
/* operadora/parcelas descem para a linha de baixo (ex.: "Crédito" / "· Mastercard") */
.pdv-pag-forma-label > span { flex-basis: 100%; }
.pdv-del-pag {
  background: none; border: none;
  color: #cbd5e1;
  cursor: pointer; border-radius: 6px;
  width: 28px; height: 28px;
  display: flex; align-items: center; justify-content: center;
  transition: all .12s;
}
.pdv-del-pag:hover { background: #fee2e2; color: #dc2626; }

/* Status do pagamento */
.pdv-pag-status {
  margin: 14px 20px 0;
  border-radius: 10px;
  padding: 12px 16px;
  font-size: 13px; font-weight: 600;
  display: flex; align-items: center;
  min-height: 44px;
}
.pdv-status--neutro {
  background: #f8fafc;
  color: #94a3b8; font-weight: 400; font-size: 12px;
  border: 1px dashed #e2e8f0;
}
.pdv-status--ok     { background: #f0fdf4; color: #16a34a; border: 1px solid #bbf7d0; }
.pdv-status--troco  { background: #eff6ff; color: #2563eb; border: 1px solid #bfdbfe; }
.pdv-status--falta  { background: #fffbeb; color: #d97706; border: 1px solid #fde68a; }

.pdv-status-hint, .pdv-status-ok, .pdv-status-troco, .pdv-status-falta {
  display: flex; align-items: center; width: 100%;
}

/* Separador */
.pdv-sep {
  height: 1px;
  background: #e2e8f0;
  margin: 16px 20px 0;
}

/* Botões de ação */
.pdv-acoes {
  margin-top: auto;
  padding: 16px 20px 20px;
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.pdv-btn-finalizar {
  display: flex; align-items: center; justify-content: center; gap: 8px;
  height: 58px;
  border-radius: 12px;
  border: 1.5px dashed #e2e8f0;
  background: #f8fafc;
  color: #94a3b8;
  font-size: 16px; font-weight: 700;
  cursor: not-allowed;
  transition: all .2s;
  position: relative;
  letter-spacing: .01em;
}
.pdv-btn-finalizar--ok {
  border: none;
  background: linear-gradient(135deg, #10b981 0%, #059669 100%);
  color: white;
  cursor: pointer;
  box-shadow: 0 4px 16px rgba(16,185,129,.3);
}
.pdv-btn-finalizar--ok:hover {
  transform: translateY(-1px);
  box-shadow: 0 8px 24px rgba(16,185,129,.4);
}
.pdv-btn-finalizar--ok:active { transform: translateY(0); }
.pdv-btn-finalizar:disabled { cursor: not-allowed; }

.pdv-btn-cancelar {
  display: flex; align-items: center; justify-content: center; gap: 6px;
  height: 38px;
  border-radius: 8px;
  border: 1px solid #e2e8f0;
  background: transparent;
  color: #94a3b8;
  font-size: 12px; font-weight: 600;
  cursor: pointer;
  transition: all .15s;
}
.pdv-btn-cancelar:not(:disabled):hover {
  border-color: #fca5a5;
  color: #dc2626;
  background: #fff1f2;
}
.pdv-btn-cancelar:disabled { opacity: .35; cursor: not-allowed; }

/* ── Kbd inline ── */
.pdv-kbd {
  display: inline-flex; align-items: center;
  background: rgba(0,0,0,.06);
  color: #94a3b8;
  border-radius: 4px;
  padding: 1px 6px;
  font-family: monospace; font-size: 10px;
  margin-left: 6px;
}
.pdv-btn-finalizar--ok .pdv-kbd-big {
  background: rgba(0,0,0,.15);
  color: rgba(255,255,255,.8);
}
.pdv-kbd-big {
  margin-left: auto;
  background: rgba(0,0,0,.07);
  color: #94a3b8;
  border-radius: 6px;
  padding: 3px 10px;
  font-family: monospace; font-size: 12px;
}

/* Busca produto */
.pdv-busca-num {
  width: 26px; height: 26px;
  border-radius: 6px;
  background: #e8f0fe;
  color: #3b82f6;
  font-size: 12px; font-weight: 700;
  display: flex; align-items: center; justify-content: center;
}

/* Comprovante */
.pdv-check-circle {
  width: 72px; height: 72px;
  border-radius: 50%;
  background: linear-gradient(135deg, #10b981, #059669);
  display: flex; align-items: center; justify-content: center;
  margin: 0 auto;
  box-shadow: 0 4px 20px rgba(16,185,129,.4);
}
.pdv-comprovante-valores {
  background: #f8fafc;
  border-radius: 12px;
  padding: 12px 16px;
  border: 1px solid #e2e8f0;
}
.pdv-cv-linha {
  display: flex; justify-content: space-between; align-items: center;
  font-size: 14px; padding: 4px 0;
}

/* Atalhos modal */
.atalhos-grid { display: flex; flex-direction: column; gap: 6px; }
.atalho-linha { display: flex; align-items: center; gap: 12px; }
.pdv-passos { padding-left: 1.3rem; margin: 0; font-size: 13px; line-height: 1.5; color: #334155; }
.pdv-passos li { margin-bottom: 4px; }
.pdv-passos li::marker { font-weight: 700; color: rgb(var(--v-theme-primary)); }
.pdv-passos kbd {
  background: #f1f5f9; border: 1px solid #e2e8f0; border-radius: 4px;
  padding: 0 5px; font-family: monospace; font-size: 11px; font-weight: 700;
}
.atalho-key {
  min-width: 60px; text-align: center;
  background: #f8fafc; border: 1px solid #e2e8f0;
  border-radius: 6px; padding: 3px 8px;
  font-family: monospace; font-size: 11px; font-weight: 700; color: #334155;
  flex-shrink: 0;
}

/* ── Faixa de promoções ── */
.pdv-sorteio-bar {
  display: flex;
  align-items: center;
  padding: 0 18px;
  min-height: 44px;
  color: #fff;
  font-size: 14px;
  background: linear-gradient(90deg, #7e22ce 0%, #9333ea 50%, #6d28d9 100%);
  border-bottom: 2px solid #581c87;
  box-shadow: 0 2px 6px rgba(126,34,206,.35);
  flex-shrink: 0;
}
.pdv-sorteio-bar strong { font-weight: 800; }
.pdv-sorteio-bar--ok {
  background: linear-gradient(90deg, #15803d 0%, #16a34a 50%, #15803d 100%);
  border-bottom-color: #14532d;
  box-shadow: 0 2px 6px rgba(21,128,61,.35);
}
.pdv-promo-bar {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 0 18px;
  height: 46px;
  background: linear-gradient(90deg, #f59e0b 0%, #f97316 50%, #ea580c 100%);
  background-size: 200% 100%;
  animation: pdv-promo-shimmer 6s linear infinite;
  border-bottom: 2px solid #c2410c;
  box-shadow: 0 2px 6px rgba(234,88,12,.35);
  flex-shrink: 0;
  overflow: hidden;
}
@keyframes pdv-promo-shimmer {
  0% { background-position: 0% 0; }
  100% { background-position: 200% 0; }
}
.pdv-promo-icon {
  color: #fff;
  flex-shrink: 0;
  animation: pdv-promo-pulse 1.6s ease-in-out infinite;
}
@keyframes pdv-promo-pulse {
  0%, 100% { transform: scale(1); opacity: 1; }
  50% { transform: scale(1.25); opacity: .6; }
}
.pdv-promo-viewport {
  flex: 1;
  overflow: hidden;
}
.pdv-promo-texto {
  display: block;
  font-size: 16px;
  font-weight: 600;
  color: #fff;
  text-shadow: 0 1px 2px rgba(0,0,0,.25);
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
  letter-spacing: .2px;
}
.pdv-promo-texto strong {
  color: #fff;
  font-weight: 900;
  text-transform: uppercase;
  margin-right: 6px;
}
.pdv-promo-dots {
  display: flex;
  align-items: center;
  gap: 5px;
  flex-shrink: 0;
}
.pdv-promo-dot {
  width: 7px; height: 7px;
  border-radius: 50%;
  background: rgba(255,255,255,.45);
  transition: all .3s ease;
}
.pdv-promo-dot.ativo {
  background: #fff;
  width: 18px;
  border-radius: 4px;
}
.pdv-promo-dismiss {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 24px;
  height: 24px;
  border: none;
  background: rgba(255,255,255,.18);
  color: #fff;
  cursor: pointer;
  border-radius: 5px;
  flex-shrink: 0;
  opacity: .85;
  transition: all .12s;
}
.pdv-promo-dismiss:hover { opacity: 1; background: rgba(255,255,255,.35); }
.pdv-promo-vertodas {
  border: none;
  background: rgba(255,255,255,.22);
  color: #fff;
  cursor: pointer;
  border-radius: 6px;
  padding: 3px 10px;
  font-size: .78rem;
  font-weight: 700;
  white-space: nowrap;
  flex-shrink: 0;
  transition: all .12s;
}
.pdv-promo-vertodas:hover { background: rgba(255,255,255,.4); }

/* Fade entre mensagens do banner */
.pdv-promo-fade-enter-active { transition: opacity .4s ease, transform .4s ease; }
.pdv-promo-fade-leave-active { transition: opacity .3s ease, transform .3s ease; }
.pdv-promo-fade-enter-from { opacity: 0; transform: translateY(60%); }
.pdv-promo-fade-leave-to { opacity: 0; transform: translateY(-60%); }

.pdv-promo-slide-enter-active { transition: all .2s ease; }
.pdv-promo-slide-leave-active { transition: all .15s ease; }
.pdv-promo-slide-enter-from, .pdv-promo-slide-leave-to {
  height: 0; opacity: 0; padding-top: 0; padding-bottom: 0;
}

/* ── Scanner ── */
.pdv-scanner-wrap {
  position: relative;
  background: #000;
  aspect-ratio: 4/3;
  overflow: hidden;
}
.pdv-scanner-video {
  width: 100%; height: 100%;
  object-fit: cover;
  display: block;
}
.pdv-scanner-overlay {
  position: absolute; inset: 0;
  display: flex; align-items: center; justify-content: center;
}
.pdv-scanner-frame {
  width: 220px; height: 140px;
  border: 2.5px solid rgba(255,255,255,.85);
  border-radius: 10px;
  box-shadow: 0 0 0 9999px rgba(0,0,0,.45);
  position: relative;
}
.pdv-scanner-frame::before, .pdv-scanner-frame::after {
  content: '';
  position: absolute;
  width: 28px; height: 28px;
  border-color: #3b82f6;
  border-style: solid;
}
.pdv-scanner-frame::before { top: -2px; left: -2px; border-width: 3px 0 0 3px; border-radius: 6px 0 0 0; }
.pdv-scanner-frame::after  { bottom: -2px; right: -2px; border-width: 0 3px 3px 0; border-radius: 0 0 6px 0; }
.pdv-scanner-status {
  position: absolute; bottom: 12px; left: 0; right: 0;
  text-align: center; font-size: 12px; color: rgba(255,255,255,.8);
  text-shadow: 0 1px 3px rgba(0,0,0,.8);
}

/* ══ MOBILE RESPONSIVO ══════════════════════════════════════════ */
@media (max-width: 640px) {
  /* No celular o PDV ocupa a tela inteira (a app-bar global fica escondida) */
  .pdv-shell { height: 100dvh; min-height: 0; }

  /* Barra do PDV quebra em duas linhas: caixa/menu em cima, busca em baixo */
  .pdv-topbar { flex-wrap: wrap; height: auto; padding: 8px 10px; gap: 8px; }
  .pdv-brand { display: none; }              /* espaço para a busca */
  .pdv-topbar-right .pdv-info-pill { display: none; }

  /* Busca em linha própria, ocupando toda a largura e com toque confortável */
  .pdv-topbar-center { order: 3; flex: 1 0 100%; max-width: none; margin: 2px 0 0; }
  .pdv-search .v-field { min-height: 48px; border-radius: 10px !important; }
  .pdv-search input { font-size: 16px !important; }        /* evita zoom do iOS */
  .pdv-search .v-field__prepend-inner .v-icon { color: rgba(255,255,255,.7) !important; }

  /* Empilha colunas verticalmente */
  .pdv-body { flex-direction: column; overflow-y: auto; }

  .pdv-col-itens {
    flex: none;
    min-height: 0;
    overflow: visible;
  }
  .pdv-itens-wrap { max-height: 45dvh; overflow-y: auto; }

  .pdv-col-pag {
    width: 100%;
    border-left: none;
    border-top: 1px solid #e2e8f0;
    overflow: visible;
    flex: none;
  }

  /* Item da venda: NOME em cima (linha inteira) e QUANTIDADE/TOTAL/AÇÕES embaixo,
     com alvos de toque grandes (≥ 44px) — some o número de sequência pra liberar espaço */
  .pdv-item { flex-wrap: wrap; padding: 12px 14px; column-gap: 10px; row-gap: 10px; }
  .pdv-item-seq { display: none; }
  .pdv-item-info { flex: 1 1 100%; }
  .pdv-item-nome { font-size: 15px; line-height: 1.25; }
  .pdv-item-detalhe { font-size: 12px; }
  .pdv-item-qtd { width: 154px; border-width: 2px; }
  .pdv-qtd-btn { width: 50px; height: 48px; font-size: 24px; }
  .pdv-qtd-input { height: 48px; font-size: 17px; }
  .pdv-item-total { flex: 1; min-width: 0; text-align: right; font-size: 16px; }
  .pdv-item-desc, .pdv-item-del { width: 46px; height: 46px; border-radius: 10px; }
  .pdv-item-desc .v-icon, .pdv-item-del .v-icon { font-size: 24px !important; }

  /* Formas de pagamento: botões grandes e fáceis de acertar */
  .pdv-fp-btn { padding: 18px 6px; font-size: 13px; min-height: 64px; }

  /* Botão Finalizar maior para toque, fixo no rodapé para sempre poder finalizar */
  .pdv-btn-finalizar { height: 60px; font-size: 17px; }
  .pdv-acoes {
    position: sticky;
    bottom: 0;
    background: #ffffff;
    padding: 12px 16px calc(12px + env(safe-area-inset-bottom));
    box-shadow: 0 -6px 16px rgba(15, 23, 42, .1);
    z-index: 6;
  }
  .pdv-btn-cancelar { margin-top: 8px; }

  /* Totais compactos */
  .pdv-total-valor { font-size: 24px; }

  /* Ocultar atalhos de teclado no mobile */
  .pdv-kbd, .pdv-kbd-fp, .pdv-kbd-big { display: none; }

  /* Hint chips menores */
  .pdv-vazio-titulo { font-size: 14px; }
  .pdv-vazio-sub { font-size: 12px; }
}

/* Transições */
.fade-enter-active, .fade-leave-active { transition: opacity .3s; }
.fade-enter-from, .fade-leave-to { opacity: 0; }
.slide-item-enter-active { transition: all .18s ease; }
.slide-item-leave-active { transition: all .14s ease; }
.slide-item-enter-from { opacity: 0; transform: translateX(-8px); }
.slide-item-leave-to   { opacity: 0; transform: translateX(8px); }
.pdv-qr-box { max-width: 180px; }
.pdv-link-box { display: flex; align-items: center; gap: 8px; padding: 8px 12px; border: 1px dashed rgba(0,150,136,.5);
  border-radius: 10px; background: rgba(0,150,136,.06); cursor: pointer; text-align: left; }
.pdv-link-box:hover { background: rgba(0,150,136,.12); }
.pdv-link-txt { flex: 1; min-width: 0; font-size: 12px; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
</style>
 