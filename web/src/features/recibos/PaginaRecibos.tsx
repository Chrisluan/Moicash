import { useInfiniteQuery } from '@tanstack/react-query'
import { Link } from 'react-router'
import { Button } from '@/components/ui/button'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { api, exigir } from '@/lib/api'
import { formatarData, formatarMoeda } from '@/lib/formatos'

export function PaginaRecibos() {
  return (
    <>
      <h1 className="text-2xl font-semibold tracking-tight">Recibos</h1>
      <Lista />
    </>
  )
}

function Lista() {
  const { data, error, isPending, refetch, hasNextPage, fetchNextPage, isFetchingNextPage } = useInfiniteQuery({
    queryKey: ['recibos'],
    queryFn: ({ pageParam, signal }) => exigir(api.GET('/api/recibos', { signal, params: { query: { Cursor: pageParam } } })),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (pagina) => pagina.proximo ?? undefined,
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const recibos = data.pages.flatMap((pagina) => pagina.itens)
  if (recibos.length === 0) {
    return (
      <Vazio
        titulo="Nenhum recibo"
        descricao="Em Lançamentos, abra as ações de um lançamento confirmado e escolha Emitir recibo."
      />
    )
  }

  return (
    <>
      <ul className="divide-y rounded-xl border">
        {recibos.map(({ id, numero, pagador, recebedor, valorCentavos, data: dia }) => (
          <li key={id}>
            <Link to={`/recibos/${id}`} className="flex items-center justify-between gap-4 p-4">
              <div className="min-w-0">
                <p className="font-medium">Recibo {numero}</p>
                <p className="truncate text-sm text-muted-foreground">
                  {formatarData(dia)} · {pagador} para {recebedor}
                </p>
              </div>
              <span className="font-medium tabular-nums">{formatarMoeda(valorCentavos)}</span>
            </Link>
          </li>
        ))}
      </ul>
      {hasNextPage && (
        <Button variant="outline" disabled={isFetchingNextPage} onClick={() => void fetchNextPage()}>
          Carregar mais
        </Button>
      )}
    </>
  )
}
