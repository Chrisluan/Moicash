import type { Opcao } from '@/componentes/Seletor'
import type { Esquemas } from '@/lib/api'

const opcoes = (rotulos: Record<string, string>): Opcao[] =>
  Object.entries(rotulos).map(([valor, rotulo]) => ({ valor, rotulo }))

export const rotulosStatus: Record<Esquemas['StatusLancamento'], string> = {
  agendado: 'Agendado',
  pendente: 'Pendente',
  confirmado: 'Confirmado',
  conciliado: 'Conciliado',
}

export const opcoesStatus = opcoes(rotulosStatus)
export const opcoesTipoItem = opcoes({ despesa: 'Despesa', receita: 'Receita' })
export const opcoesTipo = opcoes({ despesa: 'Despesa', receita: 'Receita', transferencia: 'Transferência' })
export const opcoesForma = opcoes({
  pix: 'Pix',
  debito: 'Débito',
  credito: 'Crédito',
  dinheiro: 'Dinheiro',
  boleto: 'Boleto',
  transferencia: 'Transferência',
  cheque: 'Cheque',
  outro: 'Outro',
})
export const opcoesRepetir = opcoes({ nao: 'Não repetir', parcelada: 'Parcelado', fixa: 'Fixo, sem data para acabar' })
export const opcoesFrequencia = opcoes({
  diaria: 'Todo dia',
  semanal: 'Toda semana',
  quinzenal: 'A cada 15 dias',
  mensal: 'Todo mês',
  bimestral: 'A cada 2 meses',
  trimestral: 'A cada 3 meses',
  semestral: 'A cada 6 meses',
  anual: 'Todo ano',
})
export const opcoesFimDeSemana = opcoes({ manter: 'Manter a data', antecipar: 'Antecipar para sexta', adiar: 'Adiar para segunda' })
export const opcoesEscopo = opcoes({
  este: 'Somente este',
  esteEProximos: 'Este e os próximos',
  todos: 'Todos os não confirmados',
})
