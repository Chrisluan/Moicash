import { useQuery } from '@tanstack/react-query'
import { Dinheiro } from '@/componentes/Dinheiro'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Carregando, Falha } from '@/componentes/Estados'
import type { Intervalo } from '@/features/negocio/PaginaNegocio'
import { CartaoNumeros } from '@/features/relatorios/Numeros'
import { api, exigir } from '@/lib/api'

export function VisaoDfc({ de, ate }: Intervalo) {
  const { data, error, isPending, refetch } = useQuery({
    queryKey: ['relatorio', 'dfc', de, ate],
    queryFn: ({ signal }) => exigir(api.GET('/api/negocio/dfc', { signal, params: { query: { de, ate } } })),
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />

  return (
    <>
      <CartaoNumeros
        numeros={[
          { rotulo: 'Saldo no início', valor: <Dinheiro centavos={data.saldoInicialCentavos} /> },
          { rotulo: 'Variação', valor: <Dinheiro centavos={data.variacaoCentavos} /> },
          { rotulo: 'Saldo no fim', valor: <Dinheiro centavos={data.saldoFinalCentavos} /> },
        ]}
      />
      <div className="grid gap-4 lg:grid-cols-3">
        {data.grupos.map(({ nome, totalCentavos, linhas }) => (
          <Card key={nome}>
            <CardHeader>
              <CardTitle className="flex flex-wrap justify-between gap-2">
                {nome}
                <span className="tabular-nums">
                  <Dinheiro centavos={totalCentavos} />
                </span>
              </CardTitle>
            </CardHeader>
            <CardContent>
              <dl className="grid gap-2 text-sm">
                {linhas.length === 0 && <dt className="text-muted-foreground">Sem movimento</dt>}
                {linhas.map((linha) => (
                  <div key={linha.nome} className="flex justify-between gap-2">
                    <dt className="min-w-0 truncate text-muted-foreground">{linha.nome}</dt>
                    <dd className="tabular-nums">
                      <Dinheiro centavos={linha.valorCentavos} />
                    </dd>
                  </div>
                ))}
              </dl>
            </CardContent>
          </Card>
        ))}
      </div>
      <p className="text-sm text-muted-foreground">
        Considera o que foi confirmado em conta corrente, dinheiro e poupança em reais.
      </p>
    </>
  )
}
