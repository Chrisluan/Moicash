import { useInfiniteQuery, useMutation } from '@tanstack/react-query'
import { toast } from 'sonner'
import { useInvalidarFinancas } from '@/features/cadastros/recursos'
import { usePerguntarTransferencia } from '@/features/transferencias/pergunta'
import { api, type Esquemas, exigir, mensagemDe } from '@/lib/api'

export type Lancamento = Esquemas['LancamentoResumo']
export type Escopo = Esquemas['EscopoSerie']

export type Filtros = { De?: string; Ate?: string; FaturaId?: string; ContaId?: string; CategoriaId?: string; Tipo?: string; Status?: string; Busca?: string }

type Alvo = { id: string; rev: number }
type Acao = Alvo &
  (
    | { acao: 'confirmar' | 'desconfirmar' | 'estornar' }
    | { acao: 'conciliar'; contaId: string; conciliado: boolean }
    | { acao: 'excluir'; escopo: Escopo }
  )

const parametros = ({ id, rev }: Alvo) => ({ path: { id }, header: { 'If-Match': `"${rev}"` } })

export function useLancamentos(filtros: Filtros) {
  return useInfiniteQuery({
    queryKey: ['lancamentos', filtros],
    queryFn: ({ pageParam, signal }) =>
      exigir(api.GET('/api/lancamentos', { signal, params: { query: { ...filtros, Cursor: pageParam } } })),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (pagina) => pagina.proximo ?? undefined,
  })
}

export function useSalvarLancamento(atual: Lancamento | undefined, aoSalvar: () => void) {
  const invalidar = useInvalidarFinancas()
  const perguntar = usePerguntarTransferencia()
  return useMutation({
    mutationFn: (body: Esquemas['DadosLancamento']) =>
      atual
        ? exigir(api.PUT('/api/lancamentos/{id}', { params: parametros(atual), body }))
        : exigir(api.POST('/api/lancamentos', { body })),
    onSuccess: async (salvo) => {
      aoSalvar()
      toast.success('Lançamento salvo')
      if (!atual || (!atual.dataEfetiva && salvo.dataEfetiva)) perguntar(salvo)
      await invalidar()
    },
  })
}

async function executar(acao: Acao): Promise<Lancamento | undefined> {
  const params = parametros(acao)
  switch (acao.acao) {
    case 'confirmar':
      return exigir(api.POST('/api/lancamentos/{id}/confirmar', { params, body: {} }))
    case 'desconfirmar':
      return exigir(api.POST('/api/lancamentos/{id}/desconfirmar', { params }))
    case 'estornar':
      return exigir(api.POST('/api/lancamentos/{id}/estornar', { params, body: {} }))
    case 'conciliar':
      await exigir(
        api.POST('/api/lancamentos/{id}/conciliar', { params, body: { contaId: acao.contaId, conciliado: acao.conciliado } }),
      )
      return undefined
    case 'excluir':
      await exigir(api.DELETE('/api/lancamentos/{id}', { params: { ...params, query: { escopo: acao.escopo } } }))
      return undefined
  }
}

export function useAcaoLancamento() {
  const invalidar = useInvalidarFinancas()
  const perguntar = usePerguntarTransferencia()
  return useMutation({
    mutationFn: executar,
    onSuccess: async (lancamento, { acao }) => {
      if (acao === 'confirmar' && lancamento) perguntar(lancamento)
      await invalidar()
    },
    onError: (erro) => toast.error(mensagemDe(erro)),
  })
}

export function useReordenar() {
  const invalidar = useInvalidarFinancas()
  return useMutation({
    mutationFn: (ids: string[]) => exigir(api.POST('/api/lancamentos/reordenar', { body: { ids } })),
    onSuccess: invalidar,
    onError: (erro) => toast.error(mensagemDe(erro)),
  })
}

export function useLote(aoConcluir: () => void) {
  const invalidar = useInvalidarFinancas()
  return useMutation({
    mutationFn: (body: Esquemas['DadosLote']) => exigir(api.POST('/api/lancamentos/lote', { body })),
    onSuccess: async () => {
      aoConcluir()
      await invalidar()
    },
    onError: (erro) => toast.error(mensagemDe(erro)),
  })
}
