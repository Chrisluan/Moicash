import { useQuery } from '@tanstack/react-query'
import { ChevronLeftIcon, ChevronRightIcon } from 'lucide-react'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { Exportar } from '@/componentes/Exportar'
import { useFiltros } from '@/componentes/useFiltros'
import { formatarNumero, rotulosClasse, rotulosTipo } from '@/features/investimentos/classes'
import { CartaoNumeros } from '@/features/relatorios/Numeros'
import { TabelaRelatorio } from '@/features/relatorios/TabelaRelatorio'
import { api, type Esquemas, exigir } from '@/lib/api'
import { formatarComSinal, formatarMesCurto, formatarMoeda, hojeIso } from '@/lib/formatos'

export function VisaoImposto() {
  const { ler, mudar } = useFiltros()
  const ano = Number(ler('ano')) || Number(hojeIso().slice(0, 4))

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="flex items-center gap-1">
          <Button variant="outline" size="icon" aria-label="Ano anterior" onClick={() => mudar('ano', String(ano - 1))}>
            <ChevronLeftIcon />
          </Button>
          <span aria-live="polite" className="min-w-16 text-center font-medium tabular-nums">
            {ano}
          </span>
          <Button variant="outline" size="icon" aria-label="Próximo ano" onClick={() => mudar('ano', String(ano + 1))}>
            <ChevronRightIcon />
          </Button>
        </div>
        <Exportar
          nome={`investimentos-${ano}`}
          buscar={(formato) =>
            exigir(api.GET('/api/investimentos/imposto/{ano}/exportar', { params: { path: { ano }, query: { formato } }, parseAs: 'blob' }))
          }
        />
      </div>
      <Apuracao ano={ano} />
    </>
  )
}

function Apuracao({ ano }: { ano: number }) {
  const { data, error, isPending, refetch } = useQuery({
    queryKey: ['relatorio', 'imposto-investimentos', ano],
    queryFn: ({ signal }) => exigir(api.GET('/api/investimentos/imposto/{ano}', { signal, params: { path: { ano } } })),
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const { meses, exterior, bens, proventos } = data
  const comMovimento = meses.filter((mes) => teveMovimento(mes))
  if (comMovimento.length === 0 && bens.length === 0 && proventos.length === 0) {
    return <Vazio titulo="Nada a declarar neste ano" descricao="Registre operações ou escolha outro ano." />
  }
  const temExterior = [exterior.rendimentosCentavos, exterior.resultadoVendasCentavos, exterior.baseCentavos, exterior.prejuizoCentavos].some(Boolean)

  return (
    <>
      <p className="text-sm text-muted-foreground">
        Estimativa para conferência com as notas e com o programa da Receita Federal. O DARF {data.darfBolsa} cobre ações, opções, ETF, BDR e
        fundos imobiliários; o {data.darfCripto} cobre criptomoedas no Brasil. Os dois vencem no último dia útil do mês seguinte. Valor abaixo
        de R$ 10,00 acumula para o próximo mês.
      </p>
      {meses.some(({ semRegra }) => semRegra) && (
        <Alert>
          <AlertDescription>O sistema calcula imposto a partir de 2024. Neste ano aparecem só os resultados, e os prejuízos seguem para os anos seguintes.</AlertDescription>
        </Alert>
      )}
      <h2 className="text-lg font-medium">Imposto mês a mês</h2>
      {comMovimento.length === 0 ? (
        <Vazio titulo="Nenhuma venda no ano" descricao="Só vendas geram imposto mensal." />
      ) : (
        <TabelaRelatorio
          colunas={['Mês', 'Operações comuns', 'Day trade', 'Fundos imobiliários', 'Isento em ações', `DARF ${data.darfBolsa}`, `DARF ${data.darfCripto}`]}
          linhas={comMovimento.map((mes) => ({
            id: mes.mes,
            titulo: formatarMesCurto(mes.mes),
            detalhe: detalhe(mes),
            valores: [
              formatarComSinal(mes.comum.resultadoCentavos),
              formatarComSinal(mes.dayTrade.resultadoCentavos),
              formatarComSinal(mes.imobiliario.resultadoCentavos),
              formatarMoeda(mes.isentoAcoesCentavos),
              formatarMoeda(mes.darfBolsaCentavos),
              formatarMoeda(mes.darfCriptoCentavos),
            ],
          }))}
        />
      )}
      <h2 className="text-lg font-medium">Prejuízo a compensar no fim do ano</h2>
      <CartaoNumeros
        numeros={[
          { rotulo: 'Operações comuns', valor: formatarMoeda(meses[11].comum.prejuizoCentavos) },
          { rotulo: 'Day trade', valor: formatarMoeda(meses[11].dayTrade.prejuizoCentavos) },
          { rotulo: 'Fundos imobiliários', valor: formatarMoeda(meses[11].imobiliario.prejuizoCentavos) },
        ]}
      />
      {temExterior && (
        <>
          <h2 className="text-lg font-medium">Exterior</h2>
          <CartaoNumeros
            numeros={[
              { rotulo: 'Rendimentos', valor: formatarMoeda(exterior.rendimentosCentavos) },
              { rotulo: 'Resultado das vendas', valor: formatarComSinal(exterior.resultadoVendasCentavos) },
              { rotulo: 'Perda compensada', valor: formatarMoeda(exterior.compensadoCentavos) },
              { rotulo: 'Base de cálculo', valor: formatarMoeda(exterior.baseCentavos) },
              { rotulo: 'Imposto na declaração', valor: formatarMoeda(exterior.impostoCentavos) },
            ]}
          />
          <p className="text-sm text-muted-foreground">
            Pago uma vez por ano na declaração, com 15% sobre o ganho em reais. O imposto já pago no exterior não é descontado aqui.
          </p>
        </>
      )}
      {bens.length > 0 && (
        <>
          <h2 className="text-lg font-medium">Bens e direitos, pelo custo</h2>
          <TabelaRelatorio
            colunas={['Investimento', `31/12/${ano - 1}`, `31/12/${ano}`]}
            linhas={bens.map((bem) => ({
              id: `${bem.classe}-${bem.nome}`,
              titulo: bem.codigo ?? bem.nome,
              detalhe: `${rotulosClasse[bem.classe]} · de ${formatarNumero(bem.quantidadeAnterior)} para ${formatarNumero(bem.quantidade)}`,
              valores: [formatarMoeda(bem.custoAnteriorCentavos), formatarMoeda(bem.custoCentavos)],
            }))}
          />
        </>
      )}
      {proventos.length > 0 && (
        <>
          <h2 className="text-lg font-medium">Proventos recebidos</h2>
          <TabelaRelatorio
            colunas={['Investimento', 'Valor bruto', 'Imposto retido']}
            linhas={proventos.map((provento) => ({
              id: `${provento.nome}-${provento.tipo}`,
              titulo: provento.codigo ?? provento.nome,
              detalhe: rotulosTipo[provento.tipo],
              valores: [formatarMoeda(provento.valorCentavos), formatarMoeda(provento.impostoRetidoCentavos)],
            }))}
          />
        </>
      )}
      <p className="text-sm text-muted-foreground">
        Renda fixa, Tesouro, fundos e previdência têm o imposto retido pela instituição e não entram no DARF. O ganho na venda de imóvel não é
        calculado aqui.
      </p>
    </>
  )
}

function teveMovimento({ comum, dayTrade, imobiliario, isentoAcoesCentavos, vendasAcoesCentavos, vendasCriptoCentavos, darfBolsaCentavos }: Esquemas['MesInvestimentos']) {
  return [
    comum.resultadoCentavos,
    dayTrade.resultadoCentavos,
    imobiliario.resultadoCentavos,
    isentoAcoesCentavos,
    vendasAcoesCentavos,
    vendasCriptoCentavos,
    darfBolsaCentavos,
  ].some(Boolean)
}

function detalhe({ vendasAcoesCentavos, vendasCriptoCentavos, comum, dayTrade, imobiliario, retidoUsadoCentavos, darfBolsaAcumuladoCentavos }: Esquemas['MesInvestimentos']) {
  const compensado = comum.compensadoCentavos + dayTrade.compensadoCentavos + imobiliario.compensadoCentavos
  return [
    vendasAcoesCentavos > 0 && `${formatarMoeda(vendasAcoesCentavos)} vendidos em ações`,
    vendasCriptoCentavos > 0 && `${formatarMoeda(vendasCriptoCentavos)} em cripto`,
    compensado > 0 && `${formatarMoeda(compensado)} de prejuízo compensado`,
    retidoUsadoCentavos > 0 && `${formatarMoeda(retidoUsadoCentavos)} de imposto retido usado`,
    darfBolsaAcumuladoCentavos > 0 && `${formatarMoeda(darfBolsaAcumuladoCentavos)} a somar no próximo DARF`,
  ]
    .filter(Boolean)
    .join(' · ')
}
