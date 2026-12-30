import { useQuery } from '@tanstack/react-query'
import { Dinheiro } from '@/componentes/Dinheiro'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { Carregando, Falha } from '@/componentes/Estados'
import { Exportar } from '@/componentes/Exportar'
import type { Intervalo } from '@/features/negocio/PaginaNegocio'
import { useIsMobile } from '@/hooks/use-mobile'
import { api, type Esquemas, exigir } from '@/lib/api'
import { formatarMesCurto } from '@/lib/formatos'
import { cn } from '@/lib/utils'

const estilos: Record<Esquemas['TipoLinhaDre'], string> = {
  grupo: 'font-medium',
  categoria: 'text-muted-foreground',
  resultado: 'bg-muted/50 font-semibold',
}

export function VisaoDre({ de, ate }: Intervalo) {
  const celular = useIsMobile()
  const { data, error, isPending, refetch } = useQuery({
    queryKey: ['relatorio', 'dre', de, ate],
    queryFn: ({ signal }) => exigir(api.GET('/api/negocio/dre', { signal, params: { query: { de, ate } } })),
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const meses = celular || data.meses.length < 2 ? [] : data.meses

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="text-lg font-medium">Demonstração do resultado</h2>
        <Exportar
          nome={`dre-${ate.slice(0, 7)}`}
          buscar={(formato) => exigir(api.GET('/api/negocio/dre/exportar', { params: { query: { de, ate, formato } }, parseAs: 'blob' }))}
        />
      </div>
      <div className="rounded-xl border">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead className="pl-4">Linha</TableHead>
              {meses.map((mes) => (
                <TableHead key={mes} className="text-right">
                  {formatarMesCurto(mes)}
                </TableHead>
              ))}
              <TableHead className="pr-4 text-right">Total</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {data.linhas.map(({ tipo, nome, porMesCentavos, totalCentavos }, indice) => (
              <TableRow key={`${indice}-${nome}`} className={estilos[tipo]}>
                <TableCell className={cn('min-w-32 pl-4 whitespace-normal', tipo === 'categoria' && 'pl-8')}>{nome}</TableCell>
                {meses.map((mes, posicao) => (
                  <TableCell key={mes} className="text-right tabular-nums">
                    <Dinheiro centavos={porMesCentavos[posicao]} />
                  </TableCell>
                ))}
                <TableCell className="pr-4 text-right tabular-nums">
                  <Dinheiro centavos={totalCentavos} />
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </div>
      <p className="text-sm text-muted-foreground">
        Demonstração gerencial por competência, só com contas em reais. Receitas sem grupo entram na receita bruta e despesas sem grupo, nas
        despesas operacionais. Ajuste os grupos em Contabilidade.
      </p>
    </>
  )
}
