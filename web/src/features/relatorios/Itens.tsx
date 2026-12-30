import { Dinheiro } from '@/componentes/Dinheiro'
import { Button } from '@/components/ui/button'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { type Consulta, type Grupo, useItens } from '@/features/relatorios/useRelatorios'
import { formatarData } from '@/lib/formatos'

type Propriedades = { consulta: Consulta; grupo: Grupo; somente?: 'receita' | 'despesa' }

export function Itens({ consulta, grupo, somente }: Propriedades) {
  const { data, error, isPending, refetch, hasNextPage, fetchNextPage, isFetchingNextPage } = useItens(consulta, grupo)
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const itens = data.pages.flatMap((pagina) => pagina.itens).filter(({ tipo }) => !somente || tipo === somente)
  if (itens.length === 0 && !hasNextPage) return <Vazio titulo="Nenhum lançamento" descricao="Não há itens neste período." />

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
            <span className="font-medium whitespace-nowrap tabular-nums">
              <Dinheiro centavos={valorCentavos} moeda={consulta.Moeda} comSinal />
            </span>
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
