import { useQuery } from '@tanstack/react-query'
import { api, ErroApi, exigir } from '@/lib/api'

export function usePerfil() {
  return useQuery({
    queryKey: ['eu'],
    queryFn: ({ signal }) => exigir(api.GET('/api/eu', { signal })),
    retry: (falhas, erro) => !(erro instanceof ErroApi) && falhas < 1,
  })
}

export function semSessao(erro: unknown) {
  return erro instanceof ErroApi && erro.status === 401
}
