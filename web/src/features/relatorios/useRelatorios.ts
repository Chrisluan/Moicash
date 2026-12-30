import { keepPreviousData, useInfiniteQuery, useQuery } from '@tanstack/react-query'
import { useCadastro } from '@/features/cadastros/recursos'
import { api, exigir } from '@/lib/api'

export type Consulta = {
  De: string
  Ate: string
  Regime?: string
  Agrupar?: string
  Moeda?: string
  SomenteConfirmados?: boolean
}

export type Grupo = { GrupoId?: string; SemGrupo?: boolean }

export function useMoedas() {
  const { data: contas } = useCadastro('contas')
  const moedas = [...new Set(contas?.map(({ moeda }) => moeda))].toSorted()
  return { moedas, principal: moedas.length === 0 || moedas.includes('BRL') ? 'BRL' : moedas[0] }
}

export function useResumo(consulta: Consulta) {
  return useQuery({
    queryKey: ['relatorio', 'resumo', consulta],
    queryFn: ({ signal }) => exigir(api.GET('/api/relatorios/resumo', { signal, params: { query: consulta } })),
  })
}

export function useItens(consulta: Consulta, grupo: Grupo) {
  return useInfiniteQuery({
    queryKey: ['relatorio', 'itens', consulta, grupo],
    queryFn: ({ pageParam, signal }) =>
      exigir(api.GET('/api/relatorios/itens', { signal, params: { query: { ...consulta, ...grupo, Cursor: pageParam } } })),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (pagina) => pagina.proximo ?? undefined,
  })
}

export function useFluxo({ De: de, Ate: ate, Moeda: moeda }: Consulta) {
  return useQuery({
    queryKey: ['relatorio', 'fluxo', de, ate, moeda],
    queryFn: ({ signal }) => exigir(api.GET('/api/relatorios/fluxo', { signal, params: { query: { de, ate, moeda } } })),
  })
}

export function useFluxoDiario({ De: de, Ate: ate, Moeda: moeda }: Consulta, contas?: string[]) {
  return useQuery({
    queryKey: ['relatorio', 'fluxo-diario', de, ate, moeda, contas],
    queryFn: ({ signal }) => exigir(api.GET('/api/relatorios/fluxo-diario', { signal, params: { query: { de, ate, moeda, contas } } })),
    placeholderData: keepPreviousData,
  })
}

export function useBalanco({ Ate: data, Moeda: moeda }: Consulta) {
  return useQuery({
    queryKey: ['relatorio', 'balanco', data, moeda],
    queryFn: ({ signal }) => exigir(api.GET('/api/relatorios/balanco', { signal, params: { query: { data, moeda } } })),
  })
}

export function usePendencias(consulta: { De?: string; Ate?: string; Moeda?: string; Limite?: number }) {
  return useInfiniteQuery({
    queryKey: ['relatorio', 'pendencias', consulta],
    queryFn: ({ pageParam, signal }) =>
      exigir(api.GET('/api/relatorios/pendencias', { signal, params: { query: { ...consulta, Cursor: pageParam } } })),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (pagina) => pagina.proximo ?? undefined,
  })
}

export function useAcompanhamento(de: string, ate: string) {
  return useQuery({
    queryKey: ['relatorio', 'metas', de, ate],
    queryFn: ({ signal }) => exigir(api.GET('/api/metas/acompanhamento', { signal, params: { query: { de, ate } } })),
  })
}
