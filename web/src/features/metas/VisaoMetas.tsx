import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { rotulosTipoMeta } from '@/features/metas/tipos'
import { TabelaRelatorio } from '@/features/relatorios/TabelaRelatorio'
import { type Consulta, useAcompanhamento } from '@/features/relatorios/useRelatorios'
import { formatarMoeda } from '@/lib/formatos'

export function VisaoMetas({ consulta }: { consulta: Consulta }) {
  const { data, error, isPending, refetch } = useAcompanhamento(consulta.De, consulta.Ate)
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  if (data.length === 0) return <Vazio titulo="Nenhuma meta no período" descricao="Crie metas para comparar o planejado com o realizado." />

  return (
    <>
      <TabelaRelatorio
        colunas={['Meta', 'Planejado', 'Confirmado', 'Projetado', 'Diferença']}
        linhas={data.map(({ id, nome, tipo, moeda, planejadoCentavos, confirmadoCentavos, projetadoCentavos }) => ({
          id,
          titulo: nome,
          detalhe: rotulosTipoMeta[tipo],
          valores: [planejadoCentavos, confirmadoCentavos, projetadoCentavos, projetadoCentavos - planejadoCentavos].map((valor) =>
            formatarMoeda(valor, moeda),
          ),
        }))}
      />
      <p className="text-sm text-muted-foreground">
        Conta por mês inteiro, pela competência. Metas de projeto somam todo o projeto.
      </p>
    </>
  )
}
