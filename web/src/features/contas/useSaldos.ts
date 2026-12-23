import { useQuery } from '@tanstack/react-query'
import { api, exigir } from '@/lib/api'

export function useSaldos(ate?: string) {
  return useQuery({
    queryKey: ['saldos', ate],
    queryFn: ({ signal }) => exigir(api.GET('/api/contas/saldos', { signal, params: { query: { ate } } })),
  })
}
