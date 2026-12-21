/**
 * Voucher de PARCERIA — imprime a ARTE PRONTA (imagem) do parceiro, sem alterar nada,
 * em 10×15 cm, 4 por folha A4 (2×2). A imagem é encaixada inteira (sem cortar/distorcer).
 */

export const VOUCHER_PADRAO = '/vouchers/parceria-ultra.jpg'
/** Artes prontas. As "Só EcoGranel" não têm marca de parceiro e mudam só o endereço de retirada. */
export const VOUCHERS = [
  { v: VOUCHER_PADRAO, t: 'Com a Ultra – Rio Claro' },
  { v: '/vouchers/voucher-presente-rio-claro.jpg', t: 'Só EcoGranel – Rio Claro' },
  { v: '/vouchers/voucher-presente-aracatuba.jpg', t: 'Só EcoGranel – Araçatuba' },
  { v: '/vouchers/voucher-presente-duas-lojas.jpg', t: 'Só EcoGranel – as duas lojas' },
]

/** Arte lembrada no navegador; se for uma arte pronta que saiu da lista, usa a equivalente nova. */
export function arteValida(v: string | null): string {
  if (!v) return VOUCHER_PADRAO
  if (!v.startsWith('/vouchers/') || VOUCHERS.some(x => x.v === v)) return v
  return VOUCHERS[v.includes('aracatuba') ? 2 : v.includes('duas-lojas') ? 3 : 1].v
}

const W = 100   // mm
const H = 146   // mm (2 × 146 + 2 de vão cabe nos 297 mm do A4)

async function toDataUrl(url: string): Promise<string> {
  if (!url || url.startsWith('data:')) return url
  try {
    const b = await (await fetch(url)).blob()
    return await new Promise(r => { const fr = new FileReader(); fr.onload = () => r(String(fr.result)); fr.readAsDataURL(b) })
  } catch { return url }
}

/** Abre a impressão: 4 cópias da arte por A4, sem margem. */
export async function imprimirVoucherParceria(imagem: string, folhas: number): Promise<void> {
  const src = await toDataUrl(imagem || VOUCHER_PADRAO)
  const n = Math.max(1, Math.min(50, folhas || 1))
  const um = `<div class="vch"><img src="${src}"></div>`
  const paginas = Array.from({ length: n }, () => `<div class="pag">${um}${um}${um}${um}</div>`).join('')
  const html = `<!doctype html><html><head><meta charset="utf-8"><title>Voucher de parceria</title>
    <style>
      @page { size: A4; margin: 0; }
      html, body { margin: 0; padding: 0; }
      .pag { width: 210mm; height: 296mm; display: grid; grid-template-columns: ${W}mm ${W}mm;
        grid-template-rows: ${H}mm ${H}mm; gap: 2mm; justify-content: center; align-content: center;
        page-break-after: always; break-after: page; }
      .pag:last-child { page-break-after: auto; break-after: auto; }
      .vch { width: ${W}mm; height: ${H}mm; display: flex; align-items: center; justify-content: center;
        outline: 1px dashed #bbb; }
      .vch img { max-width: 100%; max-height: 100%; object-fit: contain; display: block; }
    </style></head><body>${paginas}
    <script>window.onload=function(){setTimeout(function(){window.print();setTimeout(function(){window.close()},300)},300)}<\/script>
    </body></html>`
  const w = window.open('', '_blank')
  if (!w) { alert('Permita pop-ups para imprimir os vouchers.'); return }
  w.document.write(html)
  w.document.close()
}
