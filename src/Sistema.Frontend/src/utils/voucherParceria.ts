/**
 * Voucher de PARCERIA (ex.: Academia Ultra × EcoGranel) — 10 cm × 15 cm, 4 por folha A4 (2×2).
 * Layout natural (bege/verde) com logo do parceiro + logo EcoGranel, % de desconto na
 * 1ª compra, presente opcional, endereço da loja e regras de uso.
 */

export interface VoucherParceriaOpts {
  parceiroNome: string           // ex.: "Academia Ultra"
  parceiroLogo?: string | null   // dataURL/URL da logo do parceiro
  desconto: number               // % na primeira compra
  presente: boolean              // mostra o bloco "presente especial"
  presenteTexto: string
  lojaNome: string               // ex.: "ECOGRANEL – RIO CLARO"
  lojaEndereco: string
  instagram: string
  regras: string[]
  folhas: number                 // nº de folhas (4 vouchers por folha)
}

const LOGO_ECO = '/logo-ecogranel.png'

const esc = (s: string) => (s ?? '').replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' } as any)[c])

async function toDataUrl(url: string): Promise<string> {
  if (!url || url.startsWith('data:')) return url
  try {
    const b = await (await fetch(url)).blob()
    return await new Promise(r => { const fr = new FileReader(); fr.onload = () => r(String(fr.result)); fr.readAsDataURL(b) })
  } catch { return url }
}

export function voucherHtml(o: VoucherParceriaOpts, logoEco: string): string {
  const parc = o.parceiroLogo
    ? `<img class="lg-parc" src="${o.parceiroLogo}">`
    : `<div class="lg-parc-txt">${esc(o.parceiroNome)}</div>`
  return `<div class="vch">
    <div class="topo">${parc}<div class="sep"></div><img class="lg-eco" src="${logoEco}"></div>
    <div class="faixa"><div class="f1">UMA PARCERIA QUE INCENTIVA</div><div class="f2">SAÚDE E BEM-ESTAR!</div></div>
    <div class="sub">A EcoGranel e ${esc(o.parceiroNome)} prepararam benefícios especiais para você!</div>
    <div class="cupom">
      <div class="g1">VOCÊ GANHOU</div>
      <div class="g2"><span class="pct">${o.desconto}%</span> OFF!</div>
      <div class="g3">Tenha <b>${o.desconto}% de desconto</b> na sua <b class="am">primeira compra</b> na EcoGranel,
        mediante apresentação deste voucher impresso no momento da compra.</div>
    </div>
    ${o.presente ? `<div class="presente"><div class="ic">🎁</div><div>
      <div class="p1">E TEM MAIS: UM PRESENTE ESPECIAL PARA VOCÊ!</div>
      <div class="p2">${esc(o.presenteTexto)}</div></div></div>` : ''}
    <div class="loja"><div class="ic">📍</div><div>
      <div class="l0">${o.presente ? 'Retire seu presente em nossa loja:' : 'Use seu voucher em nossa loja:'}</div>
      <div class="l1">${esc(o.lojaNome)}</div>
      <div class="l2">${esc(o.lojaEndereco)}</div></div></div>
    <div class="rod">
      <div class="ig"><b>SIGA A ECOGRANEL!</b><br>📷 ${esc(o.instagram)}</div>
      <ul>${o.regras.filter(r => r.trim()).map(r => `<li>${esc(r)}</li>`).join('')}</ul>
    </div>
    <div class="slogan">Natural como deve ser.</div>
  </div>`
}

export const VOUCHER_CSS = `
  .vch { width: 100mm; height: 146mm; box-sizing: border-box; overflow: hidden; position: relative;
    background: linear-gradient(180deg,#fbf4e4 0%,#f3e6c8 100%); border: 1px dashed #bbb;
    font-family: 'Segoe UI', Arial, sans-serif; color: #4a2e1a; display: flex; flex-direction: column;
    padding: 4mm 4mm 0; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
  .vch .topo { display: flex; align-items: center; justify-content: center; gap: 4mm; height: 20mm; }
  .vch .lg-parc { max-height: 19mm; max-width: 34mm; object-fit: contain; }
  .vch .lg-parc-txt { font-weight: 900; font-size: 13pt; color: #a0287d; max-width: 34mm; text-align: center; }
  .vch .lg-eco { max-height: 17mm; max-width: 46mm; object-fit: contain; }
  .vch .sep { width: 1px; height: 16mm; background: #6b4a2e; }
  .vch .faixa { background: #3f6b2a; color: #fff; text-align: center; margin: 2mm -4mm 0; padding: 1.5mm 2mm;
    transform: rotate(-1.2deg); }
  .vch .faixa .f1 { font-size: 8pt; font-weight: 800; letter-spacing: .3px; }
  .vch .faixa .f2 { font-size: 15pt; font-weight: 900; line-height: 1.05; }
  .vch .sub { text-align: center; font-size: 8.5pt; font-weight: 700; margin: 2.5mm 2mm 2mm; line-height: 1.25; }
  .vch .cupom { background: #2f5a22; color: #fff; border-radius: 4mm; padding: 2.5mm 4mm; text-align: center;
    border: 1px dashed #cfe3b8; outline: 2px solid #2f5a22; }
  .vch .cupom .g1 { font-size: 13pt; font-weight: 900; }
  .vch .cupom .g2 { font-size: 26pt; font-weight: 900; line-height: 1; }
  .vch .cupom .pct { color: #f7c51e; font-size: 34pt; }
  .vch .cupom .g3 { font-size: 7.6pt; line-height: 1.3; margin-top: 1mm; }
  .vch .cupom .am { color: #f7c51e; }
  .vch .presente, .vch .loja { display: flex; gap: 2.5mm; align-items: center; border-radius: 3mm; margin-top: 2mm; padding: 1.8mm 3mm; }
  .vch .presente { background: #fff8ea; border: 1px solid #e3cfa6; }
  .vch .presente .ic, .vch .loja .ic { font-size: 17pt; }
  .vch .presente .p1 { font-size: 8pt; font-weight: 900; color: #3f6b2a; }
  .vch .presente .p2 { font-size: 7pt; line-height: 1.25; }
  .vch .loja { background: #3f6b2a; color: #fff; }
  .vch .loja .l0 { font-size: 7pt; }
  .vch .loja .l1 { font-size: 9.5pt; font-weight: 900; color: #f7c51e; }
  .vch .loja .l2 { font-size: 7pt; line-height: 1.25; }
  .vch .rod { display: flex; gap: 2mm; margin-top: 2mm; background: #fff8ea; border-radius: 3mm; padding: 1.8mm 2.5mm; flex: 1 1 auto; min-height: 0; }
  .vch .rod .ig { font-size: 6.3pt; color: #3f6b2a; width: 33mm; flex: 0 0 33mm; overflow-wrap: anywhere; border-right: 1px solid #c9b48c; padding-right: 2mm; }
  .vch .rod ul { margin: 0; padding-left: 3.5mm; font-size: 6pt; line-height: 1.25; }
  .vch .rod li { margin-bottom: .4mm; }
  .vch .slogan { background: #3f6b2a; color: #fff; text-align: center; font-family: Georgia, serif; font-style: italic;
    font-size: 11pt; margin: 2mm -4mm 0; padding: 1.5mm 0; }
`

/** Abre a impressão: 4 vouchers por A4 (2×2), sem margem. */
export async function imprimirVoucherParceria(o: VoucherParceriaOpts): Promise<void> {
  const logoEco = await toDataUrl(LOGO_ECO)
  const um = voucherHtml(o, logoEco)
  const folhas = Math.max(1, Math.min(50, o.folhas || 1))
  const paginas = Array.from({ length: folhas }, () =>
    `<div class="pag">${um}${um}${um}${um}</div>`).join('')
  const html = `<!doctype html><html><head><meta charset="utf-8"><title>Voucher ${esc(o.parceiroNome)}</title>
    <style>
      @page { size: A4; margin: 0; }
      html, body { margin: 0; padding: 0; }
      .pag { width: 210mm; height: 296mm; display: grid; grid-template-columns: 100mm 100mm;
        grid-template-rows: 146mm 146mm; gap: 2mm; justify-content: center; align-content: center;
        page-break-after: always; break-after: page; }
      .pag:last-child { page-break-after: auto; break-after: auto; }
      ${VOUCHER_CSS}
    </style></head><body>${paginas}
    <script>window.onload=function(){setTimeout(function(){window.print();setTimeout(function(){window.close()},300)},300)}<\/script>
    </body></html>`
  const w = window.open('', '_blank')
  if (!w) { alert('Permita pop-ups para imprimir os vouchers.'); return }
  w.document.write(html)
  w.document.close()
}
