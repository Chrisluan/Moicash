import { lazy, Suspense } from 'react'
import { Skeleton } from '@/components/ui/skeleton'
import type { Esquemas } from '@/lib/api'

const Grafico = lazy(() => import('@/features/relatorios/Grafico'))
const espera = <Skeleton className="h-64" />

export function GraficoReceitasDespesas({ meses, moeda }: { meses: Esquemas['MesResumo'][]; moeda: string }) {
  return (
    <Suspense fallback={espera}>
      <Grafico
        tipo="barras"
        descricao="Receitas e despesas por mês"
        moeda={moeda}
        series={[
          { chave: 'receitas', rotulo: 'Receitas', cor: 'var(--chart-1)' },
          { chave: 'despesas', rotulo: 'Despesas', cor: 'var(--chart-2)' },
        ]}
        dados={meses.map(({ mes, receitasCentavos, despesasCentavos }) => ({
          mes,
          receitas: receitasCentavos,
          despesas: -despesasCentavos,
        }))}
      />
    </Suspense>
  )
}

export function GraficoSaldo({ meses, moeda }: { meses: Esquemas['MesFluxo'][]; moeda: string }) {
  return (
    <Suspense fallback={espera}>
      <Grafico
        tipo="linha"
        descricao="Saldo no fim de cada mês"
        moeda={moeda}
        series={[{ chave: 'saldo', rotulo: 'Saldo no fim do mês', cor: 'var(--chart-1)' }]}
        dados={meses.map(({ mes, saldoCentavos }) => ({ mes, saldo: saldoCentavos }))}
      />
    </Suspense>
  )
}
