import { Bar, BarChart, CartesianGrid, Line, LineChart, ReferenceLine, XAxis, YAxis } from 'recharts'
import { type ChartConfig, ChartContainer, ChartLegend, ChartLegendContent, ChartTooltip, ChartTooltipContent } from '@/components/ui/chart'
import { formatarCompacto, formatarMesCurto, formatarMoeda, formatarPercentual } from '@/lib/formatos'

type Serie = { chave: string; rotulo: string; cor: string }

export type PropriedadesGrafico = {
  tipo: 'barras' | 'linha'
  descricao: string
  moeda: string
  unidade?: 'moeda' | 'percentual'
  series: Serie[]
  dados: ({ mes: string } & Record<string, number | string>)[]
}

export default function Grafico({ tipo, descricao, moeda, unidade = 'moeda', series, dados }: PropriedadesGrafico) {
  const config: ChartConfig = Object.fromEntries(series.map(({ chave, rotulo, cor }) => [chave, { label: rotulo, color: cor }]))
  const emPercentual = unidade === 'percentual'
  const Quadro = tipo === 'barras' ? BarChart : LineChart
  return (
    <ChartContainer config={config} role="img" aria-label={descricao} className="aspect-auto h-64 w-full">
      <Quadro data={dados} margin={{ left: 0, right: 28, top: 8 }} barGap={2} barCategoryGap="28%">
        <CartesianGrid vertical={false} />
        <XAxis dataKey="mes" tickFormatter={formatarMesCurto} tickLine={false} axisLine={false} tickMargin={8} minTickGap={16} />
        <YAxis width={52} tickFormatter={emPercentual ? formatarPercentual : formatarCompacto} tickLine={false} axisLine={false} />
        <ReferenceLine y={0} stroke="var(--border)" />
        <ChartTooltip
          content={
            <ChartTooltipContent
              labelFormatter={(_, itens) => formatarMesCurto(String(itens[0]?.payload.mes))}
              formatter={(valor, nome) => (
                <span className="flex w-full justify-between gap-4">
                  <span className="text-muted-foreground">{config[String(nome)]?.label}</span>
                  <span className="font-medium tabular-nums">{emPercentual ? formatarPercentual(Number(valor)) : formatarMoeda(Number(valor), moeda)}</span>
                </span>
              )}
            />
          }
        />
        {series.length > 1 && <ChartLegend content={<ChartLegendContent />} />}
        {series.map(({ chave, cor }) =>
          tipo === 'barras' ? (
            <Bar key={chave} dataKey={chave} fill={cor} radius={[4, 4, 0, 0]} maxBarSize={24} isAnimationActive={false} />
          ) : (
            <Line key={chave} dataKey={chave} stroke={cor} strokeWidth={2} dot={{ r: 4, fill: cor }} isAnimationActive={false} />
          ),
        )}
      </Quadro>
    </ChartContainer>
  )
}
