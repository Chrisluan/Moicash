import type { Opcao } from '@/componentes/Seletor'
import type { Esquemas } from '@/lib/api'

export type Classe = Esquemas['ClasseAtivo']
export type Tipo = Esquemas['TipoOperacao']

export const rotulosClasse: Record<Classe, string> = {
  acao: 'Ação',
  opcao: 'Opção',
  fii: 'Fundo imobiliário',
  etf: 'ETF',
  bdr: 'BDR',
  rendaFixa: 'Renda fixa',
  tesouro: 'Tesouro Direto',
  fundo: 'Fundo',
  previdencia: 'Previdência',
  cripto: 'Criptomoeda',
  exterior: 'Exterior',
  imovel: 'Imóvel',
}

export const rotulosTipo: Record<Tipo, string> = {
  compra: 'Compra',
  venda: 'Venda',
  dividendo: 'Dividendo',
  jcp: 'JCP',
  rendimento: 'Rendimento',
  desdobramento: 'Desdobramento',
  bonificacao: 'Bonificação',
  vencimento: 'Vencimento sem exercício',
  exercicio: 'Exercício',
}

export const classes = Object.keys(rotulosClasse) as Classe[]
export const tipos = Object.keys(rotulosTipo) as Tipo[]

export const provento = (tipo: Tipo) => tipo === 'dividendo' || tipo === 'jcp' || tipo === 'rendimento'
export const semValor = (tipo: Tipo) => tipo === 'desdobramento' || tipo === 'vencimento' || tipo === 'exercicio'

export const opcoesClasse: Opcao[] = classes.map((valor) => ({ valor, rotulo: rotulosClasse[valor] }))

export function opcoesTipo(classe: Classe | undefined): Opcao[] {
  return tipos
    .filter((tipo) => classe === 'opcao' || (tipo !== 'vencimento' && tipo !== 'exercicio'))
    .map((valor) => ({ valor, rotulo: rotulosTipo[valor] }))
}

const numero = new Intl.NumberFormat('pt-BR', { maximumFractionDigits: 10 })

export const formatarNumero = (texto: string) => numero.format(Number(texto))
export const paraApi = (texto: string) => texto.trim().replace(',', '.')
export const paraTela = (texto: string) => texto.replace('.', ',')
export const NUMERO = /^\d{1,12}([.,]\d{1,10})?$/
