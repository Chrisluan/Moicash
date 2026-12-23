import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, type Esquemas, exigir } from '@/lib/api'

export type Preferencias = Esquemas['PreferenciasResumo']
export type Quadro = Esquemas['QuadroPainel']

const queryKey = ['preferencias']

export function usePreferencias() {
  return useQuery({ queryKey, queryFn: ({ signal }) => exigir(api.GET('/api/preferencias', { signal })) })
}

export function useSalvarPreferencias({ rev, ...atuais }: Preferencias, aoSalvar: () => void) {
  const consultas = useQueryClient()
  return useMutation({
    mutationFn: (mudancas: Partial<Esquemas['DadosPreferencias']>) =>
      exigir(
        api.PUT('/api/preferencias', { params: { header: { 'If-Match': `"${rev}"` } }, body: { ...atuais, ...mudancas } }),
      ),
    onSuccess: (salvas) => {
      consultas.setQueryData(queryKey, salvas)
      aoSalvar()
    },
    onError: () => consultas.invalidateQueries({ queryKey }),
  })
}
