import { useState } from 'react'
import { Dinheiro } from '@/componentes/Dinheiro'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { GraficoReceitasDespesas } from '@/features/relatorios/GraficosMensais'
import { Itens } from '@/features/relatorios/Itens'
import { CartaoNumeros } from '@/features/relatorios/Numeros'
import { TabelaRelatorio } from '@/features/relatorios/TabelaRelatorio'
import { type Consulta, useResumo } from '@/features/relatorios/useRelatorios'
import type { Esquemas } from '@/lib/api'
import { formatarMesCurto } from '@/lib/formatos'

type Grupo = Esquemas['GrupoResumo']

export function VisaoResumo({ consulta, porMes }: { consulta: Consulta; porMes: boolean }) {
  const [aberto, setAberto] = useState<Grupo>()
  const { data, error, isPending, refetch } = useResumo(consulta)
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  if (data.grupos.length === 0) return <Vazio titulo="Sem movimento" descricao="Não há receitas nem despesas neste período." />

  const { grupos, meses, moeda, receitasCentavos, despesasCentavos, resultadoCentavos } = data
  const formatar = (valor: number) => <Dinheiro centavos={valor} moeda={moeda} />
  const valoresDe = (grupo: Grupo) =>
    porMes
      ? [...grupo.porMesCentavos, grupo.resultadoCentavos]
      : [grupo.receitasCentavos, grupo.despesasCentavos, grupo.resultadoCentavos]
  const total = porMes
    ? [...meses.map((mes) => mes.resultadoCentavos), resultadoCentavos]
    : [receitasCentavos, despesasCentavos, resultadoCentavos]

  return (
    <>
      <CartaoNumeros
        numeros={[
          { rotulo: 'Receitas', valor: formatar(receitasCentavos) },
          { rotulo: 'Despesas', valor: formatar(despesasCentavos) },
          { rotulo: 'Resultado', valor: formatar(resultadoCentavos) },
        ]}
      />
      {porMes && <GraficoReceitasDespesas meses={meses} moeda={moeda} />}
      <TabelaRelatorio
        colunas={['Grupo', ...(porMes ? [...meses.map(({ mes }) => formatarMesCurto(mes)), 'Total'] : ['Receitas', 'Despesas', 'Resultado'])]}
        linhas={grupos.map((grupo) => ({
          id: grupo.id ?? 'sem',
          titulo: grupo.nome,
          valores: valoresDe(grupo).map(formatar),
          aoAbrir: () => setAberto(grupo),
        }))}
        total={total.map(formatar)}
      />
      {consulta.Agrupar === 'tag' && (
        <p className="text-sm text-muted-foreground">Um lançamento com duas tags aparece nas duas linhas, mas conta uma vez no total.</p>
      )}
      <JanelaEdicao
        aberta={aberto !== undefined}
        aoMudar={() => setAberto(undefined)}
        titulo={aberto?.nome ?? ''}
        descricao="Itens que formam este valor."
      >
        {aberto && <Itens consulta={consulta} grupo={aberto.id ? { GrupoId: aberto.id } : { SemGrupo: true }} />}
      </JanelaEdicao>
    </>
  )
}
