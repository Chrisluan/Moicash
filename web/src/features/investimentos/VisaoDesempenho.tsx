import { useQuery } from '@tanstack/react-query'
import { lazy, Suspense, useId } from 'react'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Skeleton } from '@/components/ui/skeleton'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { useFiltros } from '@/componentes/useFiltros'
import { CartaoNumeros } from '@/features/relatorios/Numeros'
import { TabelaRelatorio } from '@/features/relatorios/TabelaRelatorio'
import { api, exigir } from '@/lib/api'
import { deslocarMes, formatarComSinal, formatarMesCurto, formatarMoeda, formatarPercentual, hojeIso, limitesDoMes } from '@/lib/formatos'

const Grafico = lazy(() => import('@/features/relatorios/Grafico'))

const percentual = (valor: number | null) => (valor === null ? '—' : formatarPercentual(valor))

export function VisaoDesempenho() {
  const id = useId()
  const { ler, mudar } = useFiltros()
  const atual = hojeIso().slice(0, 7)
  const inicio = ler('inicio') || deslocarMes(atual, -11)
  const fim = ler('fim') || atual

  return (
    <>
      <div className="grid grid-cols-2 gap-2 sm:max-w-md">
        <div className="flex min-w-0 flex-col gap-1.5">
          <Label htmlFor={`${id}-inicio`}>Do mês</Label>
          <Input id={`${id}-inicio`} type="month" value={inicio} onChange={({ target }) => mudar('inicio', target.value)} />
        </div>
        <div className="flex min-w-0 flex-col gap-1.5">
          <Label htmlFor={`${id}-fim`}>Até o mês</Label>
          <Input id={`${id}-fim`} type="month" value={fim} onChange={({ target }) => mudar('fim', target.value)} />
        </div>
      </div>
      {inicio > fim ? (
        <Vazio titulo="Período inválido" descricao="O primeiro mês precisa ser anterior ao último." />
      ) : (
        <Resultado de={limitesDoMes(inicio).de} ate={limitesDoMes(fim).ate} />
      )}
    </>
  )
}

function Resultado({ de, ate }: { de: string; ate: string }) {
  const { data, error, isPending, refetch } = useQuery({
    queryKey: ['relatorio', 'desempenho', de, ate],
    queryFn: ({ signal }) => exigir(api.GET('/api/investimentos/desempenho', { signal, params: { query: { de, ate } } })),
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const { meses } = data
  if (meses.length === 0) return <Vazio titulo="Sem operações no período" descricao="Registre operações ou escolha outro período." />
  const comCdi = meses.some(({ cdi }) => cdi !== null)
  const comIpca = meses.some(({ ipca }) => ipca !== null)

  return (
    <>
      <CartaoNumeros
        numeros={[
          { rotulo: 'Rentabilidade', valor: formatarPercentual(data.retorno) },
          { rotulo: 'CDI', valor: percentual(data.cdi) },
          { rotulo: 'IPCA', valor: percentual(data.ipca) },
          { rotulo: 'Taxa interna ao ano', valor: percentual(data.taxaInterna) },
          { rotulo: 'Volatilidade ao ano', valor: percentual(data.volatilidade) },
          { rotulo: 'Índice Sharpe', valor: data.sharpe === null ? '—' : (data.sharpe / 100).toFixed(2).replace('.', ',') },
        ]}
      />
      <Suspense fallback={<Skeleton className="h-64" />}>
        <Grafico
          tipo="linha"
          unidade="percentual"
          descricao="Rentabilidade acumulada da carteira por mês"
          moeda="BRL"
          series={[
            { chave: 'carteira', rotulo: 'Carteira', cor: 'var(--chart-1)' },
            ...(comCdi ? [{ chave: 'cdi', rotulo: 'CDI', cor: 'var(--chart-2)' }] : []),
            ...(comIpca ? [{ chave: 'ipca', rotulo: 'IPCA', cor: 'var(--chart-3)' }] : []),
          ]}
          dados={meses.map(({ mes, acumulado, cdi, ipca }) => ({
            mes,
            carteira: acumulado,
            ...(cdi !== null && { cdi }),
            ...(ipca !== null && { ipca }),
          }))}
        />
      </Suspense>
      <TabelaRelatorio
        colunas={['Mês', 'Valor', 'Aplicado', 'No mês', 'Acumulado', 'CDI', 'IPCA']}
        linhas={meses.map((mes) => ({
          id: mes.mes,
          titulo: formatarMesCurto(mes.mes),
          valores: [
            formatarMoeda(mes.valorCentavos),
            formatarComSinal(mes.aplicadoCentavos),
            formatarPercentual(mes.retorno),
            formatarPercentual(mes.acumulado),
            percentual(mes.cdi),
            percentual(mes.ipca),
          ],
        }))}
      />
      <p className="text-sm text-muted-foreground">
        A rentabilidade desconta aportes e retiradas e depende das cotações registradas em cada mês. Mês sem cotação usa a última conhecida
        ou o custo. CDI e IPCA vêm do Banco Central e vão até o último mês divulgado. Resultado passado não garante o futuro.
      </p>
    </>
  )
}
