import { useQuery } from '@tanstack/react-query'
import { api, exigir } from '@/lib/api'

export function useSaldos() {
  return useQuery({
    queryKey: ['saldos'],
    queryFn: ({ signal }) => exigir(api.GET('/api/contas/saldos', { signal })),
  })
}
