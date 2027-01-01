import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router'
import { Dinheiro } from '@/componentes/Dinheiro'
import { Carregando, Falha } from '@/componentes/Estados'
import { Button } from '@/components/ui/button'
import { Card, CardAction, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { useMoedas } from '@/features/relatorios/useRelatorios'
import { api, type Esquemas, exigir } from '@/lib/api'
import { formatarData, formatarMoeda } from '@/lib/formatos'

export function DisponivelParaGastar() {
  const { principal } = useMoedas()
  const { data, error, refetch } = useQuery({
    queryKey: ['relatorio', 'disponivel', principal],
    queryFn: ({ signal }) => exigir(api.GET('/api/relatorios/disponivel', { signal, params: { query: { moeda: principal } } })),
  })
  return (
    <Card>
      <CardHeader>
        <CardTitle>
          <h2>Pode gastar sem comprometer nada</h2>
        </CardTitle>
        <CardAction>
          <Button asChild variant="ghost" size="sm">
            <Link to="/posso-comprar">Simular uma compra</Link>
          </Button>
        </CardAction>
      </CardHeader>
      <CardContent className="flex flex-col gap-2">
        {error ? <Falha erro={error} aoTentar={() => void refetch()} /> : !data ? <Carregando /> : <Valor disponivel={data} />}
      </CardContent>
    </Card>
  )
}

function Valor({ disponivel }: { disponivel: Esquemas['DisponivelParaGastar'] }) {
  const { moeda, disponivelCentavos, reservaCentavos, menorSaldoCentavos, dataMenorSaldo, ate } = disponivel
  const formatar = (valor: number) => formatarMoeda(valor, moeda)
  const menor = `${formatar(menorSaldoCentavos)} em ${formatarData(dataMenorSaldo)}`
  const reserva = `a reserva de ${formatar(reservaCentavos)} (uma semana dos seus gastos)`

  return (
    <>
      <p className="text-3xl font-semibold tabular-nums">
        <Dinheiro centavos={disponivelCentavos} moeda={moeda} />
      </p>
      <p className="text-sm">
        {menorSaldoCentavos < 0
          ? `Não gaste agora: seu saldo previsto fica negativo, chegando a ${menor}.`
          : disponivelCentavos === 0
            ? `Não há folga: seu menor saldo previsto é ${menor}${reservaCentavos > 0 ? ` e não passa de ${reserva}` : ''}.`
            : `Seu menor saldo previsto é ${menor}${reservaCentavos > 0 ? `; dele já foi separada ${reserva}` : ''}.`}
      </p>
      <p className="text-sm text-muted-foreground">
        Considera contas, poupança e dinheiro até {formatarData(ate)}, só com o que está lançado ou repetindo.
        {disponivel.cartaoSemContaDePagamento && ' Há cartão sem conta de pagamento: as faturas dele ficaram de fora.'}
      </p>
    </>
  )
}
