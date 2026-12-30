import { Dinheiro } from '@/componentes/Dinheiro'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { useCadastro } from '@/features/cadastros/recursos'
import { CartaoNumeros } from '@/features/relatorios/Numeros'
import { numerosPendencias } from '@/features/relatorios/numerosPendencias'
import { type Consulta, usePendencias } from '@/features/relatorios/useRelatorios'
import type { Esquemas } from '@/lib/api'
import { formatarData } from '@/lib/formatos'

export function VisaoPendencias({ consulta }: { consulta: Consulta }) {
  const { data, error, isPending, refetch, hasNextPage, fetchNextPage, isFetchingNextPage } = usePendencias({
    Ate: consulta.Ate,
    Moeda: consulta.Moeda,
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const itens = data.pages.flatMap((pagina) => pagina.itens)
  if (itens.length === 0) return <Vazio titulo="Nada pendente" descricao="Não há contas a pagar nem a receber até esta data." />

  return (
    <>
      {data.pages[0].totais.map((total) => (
        <CartaoNumeros key={total.moeda} numeros={numerosPendencias(total)} />
      ))}
      <ListaPendencias itens={itens} />
      {hasNextPage && (
        <Button variant="outline" disabled={isFetchingNextPage} onClick={() => void fetchNextPage()}>
          Carregar mais
        </Button>
      )}
    </>
  )
}

export function ListaPendencias({ itens }: { itens: Esquemas['LinhaPendencia'][] }) {
  const { data: contas } = useCadastro('contas')
  return (
    <ul className="divide-y rounded-xl border">
      {itens.map((item) => (
        <li key={item.id} className="flex items-center justify-between gap-2 p-3">
          <div className="min-w-0">
            <p className="truncate font-medium">{item.descricao}</p>
            <p className="truncate text-sm text-muted-foreground">
              {[formatarData(item.data), contas?.find(({ id }) => id === item.contaId)?.nome].filter(Boolean).join(' · ')}
            </p>
          </div>
          <div className="flex flex-col items-end gap-1">
            <span className="font-medium whitespace-nowrap tabular-nums">
              <Dinheiro centavos={item.valorCentavos} moeda={item.moeda} comSinal />
            </span>
            {item.vencida && <Badge variant="destructive">Vencida</Badge>}
          </div>
        </li>
      ))}
    </ul>
  )
}
