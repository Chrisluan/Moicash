import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, type Esquemas, exigir } from '@/lib/api'

type Tipos = {
  contas: { dados: Esquemas['DadosConta']; resumo: Esquemas['ContaResumo'] }
  cartoes: { dados: Esquemas['DadosCartao']; resumo: Esquemas['CartaoResumo'] }
  categorias: { dados: Esquemas['DadosCategoria']; resumo: Esquemas['CategoriaResumo'] }
  centros: { dados: Esquemas['DadosCentro']; resumo: Esquemas['CentroResumo'] }
  projetos: { dados: Esquemas['DadosProjeto']; resumo: Esquemas['ProjetoResumo'] }
  contatos: { dados: Esquemas['DadosContato']; resumo: Esquemas['ContatoResumo'] }
  tags: { dados: Esquemas['DadosTag']; resumo: Esquemas['TagResumo'] }
  metas: { dados: Esquemas['DadosMeta']; resumo: Esquemas['MetaResumo'] }
  regras: { dados: Esquemas['DadosRegra']; resumo: Esquemas['RegraResumo'] }
  filtros: { dados: Esquemas['DadosFiltro']; resumo: Esquemas['FiltroResumo'] }
  cenarios: { dados: Esquemas['DadosCenario']; resumo: Esquemas['CenarioResumo'] }
  ativos: { dados: Esquemas['DadosAtivo']; resumo: Esquemas['AtivoResumo'] }
  transferencias: { dados: Esquemas['DadosTransferencia']; resumo: Esquemas['TransferenciaResumo'] }
}

export type Recurso = keyof Tipos
export type Dados<R extends Recurso> = Tipos[R]['dados']
export type Resumo<R extends Recurso> = Tipos[R]['resumo']

const LIMITE = 200

const rotaDe = (recurso: Recurso) => `/api/${recurso}` as '/api/tags'
const rotaDoItem = (recurso: Recurso) => `/api/${recurso}/{id}` as '/api/tags/{id}'
const alvo = ({ id, rev }: { id: string; rev: number }) => ({ path: { id }, header: { 'If-Match': `"${rev}"` } })

async function listarTudo<R extends Recurso>(recurso: R, signal: AbortSignal) {
  const todos: Resumo<R>[] = []
  let cursor: string | undefined
  do {
    const pagina = await exigir(api.GET(rotaDe(recurso), { signal, params: { query: { Cursor: cursor, Limite: LIMITE } } }))
    todos.push(...(pagina.itens as Resumo<R>[]))
    cursor = pagina.proximo ?? undefined
  } while (cursor)
  return todos.toSorted((a, b) => a.nome.localeCompare(b.nome, 'pt-BR'))
}

export function useCadastro<R extends Recurso>(recurso: R) {
  return useQuery({ queryKey: ['cadastro', recurso], queryFn: ({ signal }) => listarTudo(recurso, signal) })
}

export function useInvalidarFinancas() {
  const consultas = useQueryClient()
  return () =>
    Promise.all(
      ['cadastro', 'lancamentos', 'extrato', 'saldos', 'fatura', 'relatorio', 'propostas'].map((chave) => consultas.invalidateQueries({ queryKey: [chave] })),
    )
}

export function useSalvar<R extends Recurso>(recurso: R, atual: Resumo<R> | undefined, aoSalvar: () => void) {
  const invalidar = useInvalidarFinancas()
  return useMutation({
    mutationFn: (body: Dados<R>) =>
      atual
        ? exigir(api.PUT(rotaDoItem(recurso), { params: alvo(atual), body }))
        : exigir(api.POST(rotaDe(recurso), { body })),
    onSuccess: async () => {
      aoSalvar()
      await invalidar()
    },
  })
}

export function useExcluir(recurso: Recurso, aoExcluir: () => void) {
  const invalidar = useInvalidarFinancas()
  return useMutation({
    mutationFn: (atual: { id: string; rev: number }) => exigir(api.DELETE(rotaDoItem(recurso), { params: alvo(atual) })),
    onSuccess: async () => {
      aoExcluir()
      await invalidar()
    },
  })
}

export function useMesclar(recurso: Exclude<Recurso, 'contas' | 'cartoes' | 'metas' | 'filtros' | 'transferencias' | 'cenarios' | 'ativos'>, atual: { id: string; rev: number }, aoMesclar: () => void) {
  const invalidar = useInvalidarFinancas()
  return useMutation({
    mutationFn: (destinoId: string) =>
      exigir(api.POST(`/api/${recurso}/{id}/mesclar` as '/api/tags/{id}/mesclar', { params: alvo(atual), body: { destinoId } })),
    onSuccess: async () => {
      aoMesclar()
      await invalidar()
    },
  })
}
