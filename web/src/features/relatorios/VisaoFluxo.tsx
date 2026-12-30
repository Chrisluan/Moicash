import { Dinheiro } from '@/componentes/Dinheiro'
import { Carregando, Falha } from '@/componentes/Estados'
import { GraficoSaldo } from '@/features/relatorios/GraficosMensais'
import { CartaoNumeros } from '@/features/relatorios/Numeros'
import { TabelaRelatorio } from '@/features/relatorios/TabelaRelatorio'
import { type Consulta, useFluxo } from '@/features/relatorios/useRelatorios'
import { formatarMesCurto } from '@/lib/formatos'

export function VisaoFluxo({ consulta }: { consulta: Consulta }) {
  const { data, error, isPending, refetch } = useFluxo(consulta)
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const { meses, moeda, saldoInicialCentavos, saldoFinalCentavos } = data
  const formatar = (valor: number) => <Dinheiro centavos={valor} moeda={moeda} />

  return (
    <>
      <CartaoNumeros
        numeros={[
          { rotulo: 'Saldo no início', valor: formatar(saldoInicialCentavos) },
          { rotulo: 'Saldo no fim', valor: formatar(saldoFinalCentavos) },
        ]}
      />
      {meses.length > 1 && <GraficoSaldo meses={meses} moeda={moeda} />}
      <TabelaRelatorio
        colunas={['Mês', 'Receitas', 'Despesas', 'Faturas de cartão', 'Transferências', 'Saldo final']}
        linhas={meses.map((mes) => ({
          id: mes.mes,
          titulo: formatarMesCurto(mes.mes),
          valores: [
            mes.receitasCentavos,
            mes.despesasCentavos,
            mes.faturasCentavos,
            mes.transferenciasCentavos,
            mes.saldoCentavos,
          ].map(formatar),
        }))}
      />
      <p className="text-sm text-muted-foreground">
        Compras no cartão entram pelo pagamento da fatura. Vencidos sem confirmação contam hoje.
      </p>
    </>
  )
}
