import { CalendarDaysIcon, CalendarRangeIcon } from 'lucide-react'
import { lazy, Suspense, useId } from 'react'
import { Link } from 'react-router'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardAction, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Skeleton } from '@/components/ui/skeleton'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { NavegadorMes } from '@/componentes/NavegadorMes'
import { useFiltros } from '@/componentes/useFiltros'
import { coresFaixa, type Faixa, faixaDoSaldo } from '@/features/relatorios/faixasSaldo'
import { ListaNumeros } from '@/features/relatorios/Numeros'
import { useFluxoDiario, useMoedas } from '@/features/relatorios/useRelatorios'
import type { Esquemas } from '@/lib/api'
import { formatarData, formatarMoeda, limitesDoMes } from '@/lib/formatos'

const GraficoSaldoDiario = lazy(() => import('@/features/relatorios/GraficoSaldoDiario'))

const situacoes: Record<Faixa, string> = {
  bom: 'Acima do mínimo',
  atencao: 'Abaixo do mínimo',
  ruim: 'Abaixo de zero',
}

export function FluxoDoMes() {
  const id = useId()
  const { mes, ler, aplicar } = useFiltros()
  const doMes = limitesDoMes(mes)
  const porDatas = ler('de') !== '' && ler('ate') !== ''
  const { de, ate } = porDatas ? { de: ler('de'), ate: ler('ate') } : doMes
  const mudarData = (nome: 'de' | 'ate', valor: string) => valor && aplicar({ de, ate, [nome]: valor })

  return (
    <Card className="min-w-0">
      <CardHeader>
        <CardTitle>
          <h2>Evolução do saldo</h2>
        </CardTitle>
        <CardAction>
          <Button asChild variant="ghost" size="sm">
            <Link to={`/relatorios/fluxo?de=${de}&ate=${ate}`} aria-label="Ver Fluxo de caixa">
              Ver tudo
            </Link>
          </Button>
        </CardAction>
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        <div className="flex flex-wrap items-end gap-2">
          {porDatas ? (
            <>
              <div className="flex flex-col gap-1.5">
                <Label htmlFor={`${id}-de`}>De</Label>
                <Input id={`${id}-de`} type="date" value={de} onChange={({ target }) => mudarData('de', target.value)} />
              </div>
              <div className="flex flex-col gap-1.5">
                <Label htmlFor={`${id}-ate`}>Até</Label>
                <Input id={`${id}-ate`} type="date" value={ate} onChange={({ target }) => mudarData('ate', target.value)} />
              </div>
              <Button variant="outline" onClick={() => aplicar({ de: '', ate: '' })}>
                <CalendarDaysIcon />
                Ver por mês
              </Button>
            </>
          ) : (
            <>
              <NavegadorMes mes={mes} aoMudar={(novo) => aplicar({ mes: novo })} />
              <Button variant="outline" onClick={() => aplicar(doMes)}>
                <CalendarRangeIcon />
                Escolher datas
              </Button>
            </>
          )}
        </div>
        {de > ate ? (
          <Vazio titulo="Período inválido" descricao="A data inicial precisa ser anterior à final." />
        ) : (
          <Conteudo de={de} ate={ate} />
        )}
      </CardContent>
    </Card>
  )
}

function Conteudo({ de, ate }: { de: string; ate: string }) {
  const { principal } = useMoedas()
  const { data, error, isPlaceholderData, refetch } = useFluxoDiario({ De: de, Ate: ate, Moeda: principal })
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
          { rotulo: 'Saldo no início', valor: formatar(saldoInicialCentavos) },
          { rotulo: `Menor saldo, em ${formatarData(menor.data)}`, valor: formatar(menor.saldoCentavos) },
          { rotulo: 'Saldo no fim', valor: formatar(saldoFinalCentavos) },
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
