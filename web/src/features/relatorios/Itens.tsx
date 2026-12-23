import { Button } from '@/components/ui/button'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { type Consulta, type Grupo, useItens } from '@/features/relatorios/useRelatorios'
import { formatarComSinal, formatarData } from '@/lib/formatos'

export function Itens({ consulta, grupo }: { consulta: Consulta; grupo: Grupo }) {
  const { data, error, isPending, refetch, hasNextPage, fetchNextPage, isFetchingNextPage } = useItens(consulta, grupo)
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const itens = data.pages.flatMap((pagina) => pagina.itens)
  if (itens.length === 0) return <Vazio titulo="Nenhum lançamento" descricao="Não há itens neste período." />

  return (
    <div className="flex max-h-[60svh] flex-col gap-4 overflow-y-auto">
      <ul className="divide-y rounded-xl border">
        {itens.map(({ id, data: dia, descricao, valorCentavos, confirmado }) => (
          <li key={id} className="flex items-center justify-between gap-2 p-3">
            <div className="min-w-0">
              <p className="truncate font-medium">{descricao}</p>
              <p className="text-sm text-muted-foreground">
                {formatarData(dia)}
                {!confirmado && ' · Previsto'}
              </p>
            </div>
            <span className="font-medium whitespace-nowrap tabular-nums">{formatarComSinal(valorCentavos, consulta.Moeda)}</span>
          </li>
        ))}
      </ul>
      {hasNextPage && (
        <Button variant="outline" disabled={isFetchingNextPage} onClick={() => void fetchNextPage()}>
          Carregar mais
        </Button>
      )}
    </div>
  )
}
