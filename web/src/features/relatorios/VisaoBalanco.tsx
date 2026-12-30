import { Dinheiro } from '@/componentes/Dinheiro'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { CartaoNumeros } from '@/features/relatorios/Numeros'
import { TabelaRelatorio } from '@/features/relatorios/TabelaRelatorio'
import { type Consulta, useBalanco } from '@/features/relatorios/useRelatorios'
import { formatarData } from '@/lib/formatos'

export function VisaoBalanco({ consulta }: { consulta: Consulta }) {
  const { data, error, isPending, refetch } = useBalanco(consulta)
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const { ativos, passivos, moeda, totalAtivosCentavos, totalPassivosCentavos, patrimonioCentavos } = data
  const formatar = (valor: number) => <Dinheiro centavos={valor} moeda={moeda} />

  return (
    <>
      <CartaoNumeros
        numeros={[
          { rotulo: 'Ativos', valor: formatar(totalAtivosCentavos) },
          { rotulo: 'Passivos', valor: formatar(totalPassivosCentavos) },
          { rotulo: `Patrimônio em ${formatarData(data.data)}`, valor: formatar(patrimonioCentavos) },
        ]}
      />
      {ativos.length + passivos.length === 0 && (
        <Vazio titulo="Nenhuma conta com saldo" descricao="Contas com saldo aparecem aqui como ativo ou passivo." />
      )}
      {[
        { titulo: 'Ativos', contas: ativos, total: totalAtivosCentavos },
        { titulo: 'Passivos', contas: passivos, total: totalPassivosCentavos },
      ]
        .filter(({ contas }) => contas.length > 0)
        .map(({ titulo, contas, total }) => (
          <TabelaRelatorio
            key={titulo}
            colunas={[titulo, 'Saldo']}
            linhas={contas.map(({ id, nome, saldoCentavos }) => ({ id, titulo: nome, valores: [formatar(saldoCentavos)] }))}
            total={[formatar(total)]}
          />
        ))}
    </>
  )
}
