import { useQuery } from '@tanstack/react-query'
import { api, exigir } from '@/lib/api'

export function useAcompanhamentoTransferencias(de: string, ate: string) {
  return useQuery({
    queryKey: ['relatorio', 'transferencias', de, ate],
    queryFn: ({ signal }) => exigir(api.GET('/api/transferencias/acompanhamento', { signal, params: { query: { de, ate } } })),
  })
}
