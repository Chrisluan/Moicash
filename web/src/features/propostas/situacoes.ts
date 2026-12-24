import type { Esquemas } from '@/lib/api'

export type Proposta = Esquemas['PropostaResumo']

const rotulos: Record<Proposta['situacao'], string> = {
  rascunho: 'Rascunho',
  enviada: 'Enviada',
  recusada: 'Recusada',
  vendida: 'Vendida',
}

export const opcoesSituacao = Object.entries(rotulos).map(([valor, rotulo]) => ({ valor, rotulo }))

export const alvoDe = ({ id, rev }: Proposta) => ({ path: { id }, header: { 'If-Match': `"${rev}"` } })

export function rotuloSituacao({ situacao, expirada, recebimento }: Proposta) {
  if (recebimento?.atrasado) return 'Pagamento atrasado'
  if (recebimento && recebimento.parcelas > 0 && recebimento.parcelas === recebimento.parcelasRecebidas) return 'Recebida'
  return expirada ? 'Fora da validade' : rotulos[situacao]
}
