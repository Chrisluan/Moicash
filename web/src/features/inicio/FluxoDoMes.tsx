import { lazy, Suspense } from 'react'
import { Link } from 'react-router'
import { Dinheiro } from '@/componentes/Dinheiro'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardAction, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { Carregando, Falha } from '@/componentes/Estados'
import { SeletorContasDoGrafico } from '@/features/inicio/ContasDoGrafico'
import { useContasDoGrafico } from '@/features/inicio/useContasDoGrafico'
import type { Periodo } from '@/features/inicio/usePeriodo'
import { coresFaixa, type Faixa, faixaDoSaldo } from '@/features/relatorios/faixasSaldo'
import { ListaNumeros } from '@/features/relatorios/Numeros'
import { useFluxoDiario, useMoedas } from '@/features/relatorios/useRelatorios'
import type { Esquemas } from '@/lib/api'
import { formatarData, formatarMoeda } from '@/lib/formatos'

const GraficoSaldoDiario = lazy(() => import('@/features/relatorios/GraficoSaldoDiario'))

const situacoes: Record<Faixa, string> = {
  bom: 'Acima do mínimo',
  atencao: 'Abaixo do mínimo',
  ruim: 'Abaixo de zero',
}

export function FluxoDoMes({ de, ate }: Periodo) {
  const { principal } = useMoedas()
  const contas = useContasDoGrafico(principal)
  return (
    <Card className="min-w-0">
      <CardHeader>
        <CardTitle>
          <h2>Evolução do saldo</h2>
        </CardTitle>
        <CardAction className="flex gap-2">
          <SeletorContasDoGrafico {...contas} />
          <Button asChild variant="ghost" size="sm">
            <Link to={`/relatorios/fluxo?de=${de}&ate=${ate}`} aria-label="Ver Fluxo de caixa">
              Ver tudo
            </Link>
          </Button>
        </CardAction>
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        <Conteudo de={de} ate={ate} contas={contas.escolhidas} />
      </CardContent>
    </Card>
  )
}

function Conteudo({ de, ate, contas }: Periodo & { contas?: string[] }) {
  const { principal } = useMoedas()
  const { data, error, isPlaceholderData, refetch } = useFluxoDiario({ De: de, Ate: ate, Moeda: principal }, contas)
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  if (!data) return <Carregando />
  return (
    <div aria-busy={isPlaceholderData} className="flex flex-col gap-4 aria-busy:opacity-50">
      <Evolucao fluxo={data} />
    </div>
  )
}

function Evolucao({ fluxo }: { fluxo: Esquemas['FluxoDiario'] }) {
  const { dias, minimoCentavos: minimo, moeda, saldoInicialCentavos, saldoFinalCentavos } = fluxo
  const formatar = (valor: number) => formatarMoeda(valor, moeda)
  const menor = dias.reduce((atual, dia) => (dia.saldoCentavos < atual.saldoCentavos ? dia : atual))
  const situacao = situacoes[faixaDoSaldo(menor.saldoCentavos, minimo)]
  const legenda: { faixa: Faixa; rotulo: string }[] = [
    { faixa: 'bom', rotulo: minimo > 0 ? `A partir de ${formatar(minimo)}` : 'Zero ou mais' },
    ...(minimo > 0 ? [{ faixa: 'atencao' as const, rotulo: `De zero até ${formatar(minimo)}` }] : []),
    { faixa: 'ruim', rotulo: 'Abaixo de zero' },
  ]

  return (
    <>
      <ListaNumeros
        numeros={[
          { rotulo: 'Saldo no início', valor: <Dinheiro centavos={saldoInicialCentavos} moeda={moeda} /> },
          { rotulo: `Menor saldo, em ${formatarData(menor.data)}`, valor: <Dinheiro centavos={menor.saldoCentavos} moeda={moeda} /> },
          { rotulo: 'Saldo no fim', valor: <Dinheiro centavos={saldoFinalCentavos} moeda={moeda} /> },
        ]}
      />
      {(minimo > 0 || menor.saldoCentavos < 0) && (
        <Badge variant={menor.saldoCentavos < 0 ? 'destructive' : 'secondary'}>{situacao}</Badge>
      )}
      <Suspense fallback={<Skeleton className="h-64" />}>
        <GraficoSaldoDiario
          fluxo={fluxo}
          descricao={`Saldo por dia. Menor saldo: ${formatar(menor.saldoCentavos)} em ${formatarData(menor.data)}. ${situacao}.`}
        />
      </Suspense>
      <ul className="flex flex-wrap gap-x-4 gap-y-1 text-sm">
        {legenda.map(({ faixa, rotulo }) => (
          <li key={faixa} className="flex items-center gap-2">
            <span aria-hidden className="size-2.5 rounded-xs" style={{ background: coresFaixa[faixa] }} />
            {rotulo}
          </li>
        ))}
      </ul>
      <p className="text-sm text-muted-foreground">
        {minimo > 0
          ? 'O mínimo é calculado pelo sistema: uma semana dos seus gastos médios nos últimos 90 dias.'
          : 'O mínimo aparece quando houver gastos confirmados nos últimos 90 dias.'}{' '}
        Dias futuros usam os valores agendados.
      </p>
    </>
  )
}
