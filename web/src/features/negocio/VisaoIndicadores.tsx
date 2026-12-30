import { useQuery } from '@tanstack/react-query'
import { Dinheiro } from '@/componentes/Dinheiro'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Carregando, Falha } from '@/componentes/Estados'
import type { Intervalo } from '@/features/negocio/PaginaNegocio'
import { ListaNumeros } from '@/features/relatorios/Numeros'
import { api, exigir } from '@/lib/api'
import { formatarMoeda, formatarPercentual } from '@/lib/formatos'

const percentual = (valor: number | null) => (valor === null ? '—' : formatarPercentual(valor))

export function VisaoIndicadores({ de, ate }: Intervalo) {
  const { data, error, isPending, refetch } = useQuery({
    queryKey: ['relatorio', 'indicadores', de, ate],
    queryFn: ({ signal }) => exigir(api.GET('/api/negocio/indicadores', { signal, params: { query: { de, ate } } })),
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />

  const quadros = [
    {
      titulo: 'Resultado',
      numeros: [
        { rotulo: 'Receita líquida', valor: <Dinheiro centavos={data.receitaLiquidaCentavos} /> },
        { rotulo: 'Resultado líquido', valor: <Dinheiro centavos={data.resultadoLiquidoCentavos} /> },
        { rotulo: 'Margem bruta', valor: percentual(data.margemBruta) },
        { rotulo: 'Margem operacional', valor: percentual(data.margemOperacional) },
        { rotulo: 'Margem líquida', valor: percentual(data.margemLiquida) },
        { rotulo: 'Crescimento da receita', valor: percentual(data.crescimentoReceita) },
      ],
    },
    {
      titulo: 'Vendas',
      numeros: [
        { rotulo: 'Propostas vendidas', valor: String(data.vendas) },
        { rotulo: 'Valor vendido', valor: formatarMoeda(data.vendidoCentavos) },
        { rotulo: 'Ticket médio', valor: data.ticketMedioCentavos === null ? '—' : formatarMoeda(data.ticketMedioCentavos) },
        { rotulo: 'Propostas que viraram venda', valor: percentual(data.conversao) },
      ],
    },
    {
      titulo: 'A receber hoje',
      numeros: [
        { rotulo: 'Em aberto', valor: formatarMoeda(data.receberCentavos) },
        { rotulo: 'Vencido', valor: formatarMoeda(data.receberVencidoCentavos) },
        { rotulo: 'Inadimplência', valor: percentual(data.inadimplencia) },
      ],
    },
  ]
  return (
    <>
      {quadros.map(({ titulo, numeros }) => (
        <Card key={titulo}>
          <CardHeader>
            <CardTitle>{titulo}</CardTitle>
          </CardHeader>
          <CardContent>
            <ListaNumeros numeros={numeros} />
          </CardContent>
        </Card>
      ))}
      <p className="text-sm text-muted-foreground">O crescimento compara com o período anterior de mesma duração.</p>
    </>
  )
}
