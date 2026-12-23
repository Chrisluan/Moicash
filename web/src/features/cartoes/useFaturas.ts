import { useMutation, useQuery } from '@tanstack/react-query'
import { toast } from 'sonner'
import { useInvalidarFinancas } from '@/features/cadastros/recursos'
import { api, type Esquemas, exigir, mensagemDe } from '@/lib/api'

export type Fatura = Esquemas['FaturaResumo']

const caminho = ({ cartaoId, competencia }: Pick<Fatura, 'cartaoId' | 'competencia'>) => ({
  path: { id: cartaoId, competencia },
})

export function useFatura(cartaoId: string, competencia: string) {
  return useQuery({
    queryKey: ['fatura', cartaoId, competencia],
    queryFn: ({ signal }) =>
      exigir(
        api.GET('/api/cartoes/{id}/faturas/{competencia}', { signal, params: caminho({ cartaoId, competencia }) }),
      ),
  })
}

export function useFechar(fatura: Fatura, aoFechar: () => void) {
  const invalidar = useInvalidarFinancas()
  return useMutation({
    mutationFn: (body: Esquemas['DadosFechamento']) =>
      exigir(api.POST('/api/cartoes/{id}/faturas/{competencia}/fechar', { params: caminho(fatura), body })),
    onSuccess: async () => {
      aoFechar()
      toast.success('Fatura fechada')
      await invalidar()
    },
  })
}

export function useReabrir(fatura: Fatura) {
  const invalidar = useInvalidarFinancas()
  return useMutation({
    mutationFn: () => exigir(api.POST('/api/cartoes/{id}/faturas/{competencia}/reabrir', { params: caminho(fatura) })),
    onSuccess: async () => {
      toast.success('Fatura reaberta')
      await invalidar()
    },
    onError: (erro) => toast.error(mensagemDe(erro)),
  })
}

export function useFaturasDoPeriodo(de: string, ate: string) {
  return useQuery({
    queryKey: ['fatura', 'periodo', de, ate],
    queryFn: ({ signal }) => exigir(api.GET('/api/cartoes/faturas', { signal, params: { query: { De: de, Ate: ate } } })),
  })
}
