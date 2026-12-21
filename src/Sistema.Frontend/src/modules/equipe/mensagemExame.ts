// Pedido de exame (admissional/demissional) para a Segurança do Trabalho de Araçatuba.
export interface PessoaExame { nome?: string | null; rg?: string | null; cpf?: string | null; nascimento?: string | null; funcao?: string | null }

export const lojaPedeExame = (nomeLoja?: string | null) =>
  (nomeLoja ?? '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').toUpperCase().includes('ARACATUBA')

const cpfFmt = (c?: string | null) => {
  const n = (c ?? '').replace(/\D/g, '')
  return n.length === 11 ? n.replace(/(\d{3})(\d{3})(\d{3})(\d{2})/, '$1.$2.$3-$4') : (c ?? '')
}
const dataFmt = (s?: string | null) => (s ? s.slice(0, 10).split('-').reverse().join('/') : '')

export const faltaNoExame = (p: PessoaExame) => [
  !p.nome?.trim() && 'nome', !p.rg?.trim() && 'RG', (p.cpf ?? '').replace(/\D/g, '').length !== 11 && 'CPF',
  !p.nascimento && 'data de nascimento', !p.funcao?.trim() && 'função',
].filter(Boolean) as string[]

export const mensagemExame = (p: PessoaExame, tipo: 'Admissional' | 'Demissional') =>
  `* Razão social: EcoGranel Produtos Naturais
* CNPJ: 58.421.485/0001-77
* Nome completo do colaborador: ${p.nome?.trim() ?? ''}
* RG: ${p.rg?.trim() ?? ''}
* CPF: ${cpfFmt(p.cpf)}
* Data de nascimento: ${dataFmt(p.nascimento)}
* Função: ${p.funcao?.trim() ?? ''}

Tipo de Exame:
${tipo}`
