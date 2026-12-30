import { useId } from 'react'
import { Area, AreaChart, CartesianGrid, ReferenceLine, XAxis, YAxis } from 'recharts'
import { Dinheiro } from '@/componentes/Dinheiro'
import { ChartContainer, ChartTooltip, ChartTooltipContent } from '@/components/ui/chart'
import { coresFaixa, faixaDoSaldo, trechosDoSaldo } from '@/features/relatorios/faixasSaldo'
import type { Esquemas } from '@/lib/api'
import { formatarCompacto, formatarData, formatarDiaMes } from '@/lib/formatos'

const rotulos: Record<string, string> = { saldoCentavos: 'Saldo' }

export default function GraficoSaldoDiario({ fluxo, descricao }: { fluxo: Esquemas['FluxoDiario']; descricao: string }) {
  const id = useId()
  const { dias, hoje, minimoCentavos: minimo, moeda } = fluxo
  const saldos = dias.map(({ saldoCentavos }) => saldoCentavos)
  const maior = Math.max(...saldos)
  const menor = Math.min(...saldos)
  const constante = maior === menor
  const cor = constante ? coresFaixa[faixaDoSaldo(maior, minimo)] : `url(#${id})`

  return (
    <ChartContainer config={{}} role="img" aria-label={descricao} className="aspect-auto h-64 w-full">
      <AreaChart data={dias} margin={{ left: 0, right: 28, top: 20 }}>
        <defs>
          <linearGradient id={id}>
            {trechosDoSaldo(saldos, minimo).flatMap(({ inicio, fim, faixa }) => [
              <stop key={`${inicio}-inicio`} offset={inicio} stopColor={coresFaixa[faixa]} />,
              <stop key={`${inicio}-fim`} offset={fim} stopColor={coresFaixa[faixa]} />,
            ])}
          </linearGradient>
        </defs>
        <CartesianGrid vertical={false} />
        <XAxis dataKey="data" tickFormatter={formatarDiaMes} tickLine={false} axisLine={false} tickMargin={8} minTickGap={24} />
        <YAxis
          width={52}
          domain={constante ? [Math.min(menor, 0), Math.max(maior, 0)] : undefined}
          tickFormatter={formatarCompacto}
          tickLine={false}
          axisLine={false}
        />
        <ChartTooltip
          content={
            <ChartTooltipContent
              hideIndicator
              labelFormatter={(_, itens) => formatarData(String(itens[0]?.payload.data))}
              formatter={(valor, nome, { payload }) => (
                <span className="grid w-full grid-cols-2 gap-x-4 gap-y-1">
                  <span className="text-muted-foreground">{rotulos[String(nome)]}</span>
                  <span className="text-right font-medium tabular-nums">
                    <Dinheiro centavos={Number(valor)} moeda={moeda} />
                  </span>
                  <span className="text-muted-foreground">No dia</span>
                  <span className="text-right tabular-nums">
                    <Dinheiro centavos={payload.movimentoCentavos} moeda={moeda} comSinal />
                  </span>
                </span>
              )}
            />
          }
        />
        <Area
          dataKey="saldoCentavos"
          type="linear"
          baseValue={0}
          stroke={cor}
          strokeWidth={2}
          fill={cor}
          fillOpacity={0.15}
          dot={dias.length === 1 && { r: 5, fill: cor, fillOpacity: 1 }}
          activeDot={({ cx, cy, payload }) => (
            <circle cx={cx} cy={cy} r={5} fill={coresFaixa[faixaDoSaldo(payload.saldoCentavos, minimo)]} stroke="var(--card)" strokeWidth={2} />
          )}
          isAnimationActive={false}
        />
        <ReferenceLine y={0} stroke="var(--muted-foreground)" />
        {minimo > 0 && <ReferenceLine y={minimo} stroke="var(--saldo-atencao)" strokeDasharray="4 4" />}
        <ReferenceLine
          x={hoje}
          stroke="var(--muted-foreground)"
          strokeDasharray="2 4"
          label={{ value: 'Hoje', position: 'top', fill: 'var(--muted-foreground)' }}
        />
      </AreaChart>
    </ChartContainer>
  )
}
