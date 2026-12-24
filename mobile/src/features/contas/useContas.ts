import { useQuery } from '@tanstack/react-query'
import { lerExtrato, listarSaldos } from '@/dados/saldos'
import { limitesDoMes } from '@/lib/formatos'
import { useAberta } from '@/sessao/Sessao'

export function useSaldos() {
  const { banco } = useAberta()
  return useQuery({ queryKey: ['saldos'], queryFn: () => listarSaldos(banco) })
}

export function useExtrato(contaId: string, mes: string) {
  const { banco } = useAberta()
  const { de, ate } = limitesDoMes(mes)
  return useQuery({ queryKey: ['extrato', contaId, mes], queryFn: () => lerExtrato(banco, contaId, de, ate) })
}
