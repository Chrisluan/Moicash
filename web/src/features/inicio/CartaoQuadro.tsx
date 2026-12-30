import type { UseQueryResult } from '@tanstack/react-query'
import { type ReactNode, useState } from 'react'
import { Link } from 'react-router'
import { Dinheiro } from '@/componentes/Dinheiro'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { Button } from '@/components/ui/button'
import { Card, CardAction, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Carregando, Falha } from '@/componentes/Estados'
import type { Quadro } from '@/features/avisos/usePreferencias'
import { useCadastro } from '@/features/cadastros/recursos'
import { useFaturasDoPeriodo } from '@/features/cartoes/useFaturas'
import { useSaldos } from '@/features/contas/useSaldos'
import { mesDe, quadros, seisMesesAte } from '@/features/inicio/quadros'
import type { Periodo } from '@/features/inicio/usePeriodo'
import { Andamento } from '@/features/metas/Andamento'
import { BarrasGrupos } from '@/features/relatorios/BarrasGrupos'
import { GraficoReceitasDespesas } from '@/features/relatorios/GraficosMensais'
import { Itens } from '@/features/relatorios/Itens'
import { ListaNumeros } from '@/features/relatorios/Numeros'
import { useAcompanhamento, useMoedas, usePendencias, useResumo, type Consulta as ConsultaRelatorio } from '@/features/relatorios/useRelatorios'
import { numerosPendencias } from '@/features/relatorios/numerosPendencias'
import { ListaPendencias } from '@/features/relatorios/VisaoPendencias'
import { AndamentoTransferencia } from '@/features/transferencias/AndamentoTransferencia'
import { useAcompanhamentoTransferencias } from '@/features/transferencias/useAcompanhamentoTransferencias'
import { formatarData, formatarMesCurto, hojeIso } from '@/lib/formatos'

const MAXIMO = 5

const conteudos: Record<Quadro, (periodo: Periodo) => ReactNode> = {
  saldos: Saldos,
  pendencias: Pendencias,
  faturas: Faturas,
  metas: Metas,
  evolucao: Evolucao,
  categorias: Categorias,
  ganhos: Ganhos,
  transferencias: Transferencias,
}

export function CartaoQuadro({ quadro, periodo }: { quadro: Quadro; periodo: Periodo }) {
  const { titulo, caminho } = quadros[quadro]
  const Conteudo = conteudos[quadro]
  return (
    <Card className="mb-4 min-w-0 break-inside-avoid">
      <CardHeader>
        <CardTitle>
          <h2>{titulo}</h2>
        </CardTitle>
        <CardAction>
          <Button asChild variant="ghost" size="sm">
            <Link to={caminho(periodo)} aria-label={`Ver ${titulo}`}>
              Ver tudo
            </Link>
          </Button>
        </CardAction>
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        <Conteudo {...periodo} />
      </CardContent>
    </Card>
  )
}

type Consulta<T> = Pick<UseQueryResult<T>, 'data' | 'error' | 'refetch'>

function Dados<T>({ consulta: { data, error, refetch }, children }: { consulta: Consulta<T>; children: (dados: T) => ReactNode }) {
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  if (data === undefined) return <Carregando />
  return children(data)
}

function Nada({ children }: { children: ReactNode }) {
  return <p className="text-sm text-muted-foreground">{children}</p>
}

function Saldos({ ate }: Periodo) {
  const hoje = hojeIso()
  return (
    <Dados consulta={useSaldos(ate)}>
      {({ totais }) =>
        totais.map(({ moeda, confirmadoCentavos, projetadoCentavos }) => (
          <ListaNumeros
            key={moeda}
            numeros={
              ate < hoje
                ? [{ rotulo: `Em ${formatarData(ate)}`, valor: <Dinheiro centavos={projetadoCentavos} moeda={moeda} /> }]
                : [
                    { rotulo: 'Hoje', valor: <Dinheiro centavos={confirmadoCentavos} moeda={moeda} /> },
                    { rotulo: `Projetado até ${formatarData(ate)}`, valor: <Dinheiro centavos={projetadoCentavos} moeda={moeda} /> },
                  ]
            }
          />
        ))
      }
    </Dados>
  )
}

function Pendencias({ de, ate }: Periodo) {
  const hoje = hojeIso()
  const comAtrasadas = de <= hoje && hoje <= ate
  const { data, error, refetch } = usePendencias({ De: comAtrasadas ? undefined : de, Ate: ate, Limite: MAXIMO })
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  if (!data) return <Carregando />
  const [{ itens, totais }] = data.pages
  if (itens.length === 0) return <Nada>Nada pendente neste período.</Nada>
  return (
    <>
      {totais.map((total) => (
        <ListaNumeros key={total.moeda} numeros={numerosPendencias(total)} />
      ))}
      <ListaPendencias itens={itens} />
    </>
  )
}

function Faturas({ de, ate }: Periodo) {
  const { data: cartoes } = useCadastro('cartoes')
  return (
    <Dados consulta={useFaturasDoPeriodo(de, ate)}>
      {(faturas) =>
        faturas.length === 0 ? (
          <Nada>Nenhuma fatura vence neste período.</Nada>
        ) : (
          <ul className="divide-y rounded-xl border">
            {faturas.map(({ cartaoId, competencia, vencimento, totalCentavos }) => {
              const cartao = cartoes?.find(({ id }) => id === cartaoId)
              return (
                <li key={`${cartaoId}-${competencia}`}>
                  <Link to={`/cartoes/${cartaoId}?mes=${mesDe(competencia)}`} className="flex items-center justify-between gap-2 p-3">
                    <div className="min-w-0">
                      <p className="truncate font-medium">{cartao?.nome}</p>
                      <p className="text-sm text-muted-foreground">Vence em {formatarData(vencimento)}</p>
                    </div>
                    <span className="font-medium whitespace-nowrap tabular-nums">
                      <Dinheiro centavos={totalCentavos} moeda={cartao?.moeda} saida />
                    </span>
                  </Link>
                </li>
              )
            })}
          </ul>
        )
      }
    </Dados>
  )
}

function Metas({ de, ate }: Periodo) {
  return (
    <Dados consulta={useAcompanhamento(de, ate)}>
      {(metas) =>
        metas.length === 0 ? (
          <Nada>Nenhuma meta neste período.</Nada>
        ) : (
          metas.slice(0, MAXIMO).map((meta) => <Andamento key={meta.id} meta={meta} />)
        )
      }
    </Dados>
  )
}

function Transferencias({ de, ate }: Periodo) {
  return (
    <Dados consulta={useAcompanhamentoTransferencias(de, ate)}>
      {(regras) =>
        regras.length === 0 ? (
          <Nada>Nenhuma transferência programada.</Nada>
        ) : (
          <ul className="flex flex-col gap-3">
            {regras.map((regra) => (
              <li key={regra.regraId}>
                <AndamentoTransferencia regra={regra} />
              </li>
            ))}
          </ul>
        )
      }
    </Dados>
  )
}

function Evolucao(periodo: Periodo) {
  const { principal } = useMoedas()
  const { de, ate } = seisMesesAte(periodo.ate)
  return (
    <Dados consulta={useResumo({ De: de, Ate: ate, Moeda: principal })}>
      {({ grupos, meses, moeda }) =>
        grupos.length === 0 ? <Nada>Sem movimento nos seis meses até {formatarMesCurto(ate)}.</Nada> : <GraficoReceitasDespesas meses={meses} moeda={moeda} />
      }
    </Dados>
  )
}

function Categorias({ de, ate }: Periodo) {
  const { principal } = useMoedas()
  const consulta = { De: de, Ate: ate, Moeda: principal, Agrupar: 'categoria' }
  const [aberto, setAberto] = useState<Aberto>()
  return (
    <Dados consulta={useResumo(consulta)}>
      {({ grupos, moeda }) => {
        const gastos = grupos
          .map(({ id, nome, despesasCentavos }) => ({ id, nome, valor: 0 - despesasCentavos }))
          .filter(({ valor }) => valor > 0)
          .toSorted((a, b) => b.valor - a.valor)
          .slice(0, MAXIMO)
        if (gastos.length === 0) return <Nada>Nenhum gasto neste período.</Nada>
        return (
          <>
            <BarrasGrupos grupos={gastos} moeda={moeda} saida aoAbrir={setAberto} />
            <JanelaCategoria consulta={consulta} aberto={aberto} somente="despesa" aoFechar={() => setAberto(undefined)} />
          </>
        )
      }}
    </Dados>
  )
}

type Aberto = { id: string | null; nome: string }

type PropriedadesJanela = { consulta: ConsultaRelatorio; aberto?: Aberto; somente: 'receita' | 'despesa'; aoFechar: () => void }

function JanelaCategoria({ consulta, aberto, somente, aoFechar }: PropriedadesJanela) {
  return (
    <JanelaEdicao aberta={aberto !== undefined} aoMudar={aoFechar} titulo={aberto?.nome ?? ''} descricao="Lançamentos desta categoria no período.">
      {aberto && <Itens consulta={consulta} grupo={aberto.id ? { GrupoId: aberto.id } : { SemGrupo: true }} somente={somente} />}
    </JanelaEdicao>
  )
}

function Ganhos({ de, ate }: Periodo) {
  const { principal } = useMoedas()
  const [aberto, setAberto] = useState<Aberto>()
  const consulta = { De: de, Ate: ate, Moeda: principal, Agrupar: 'categoria' }
  const { data: total, error: erroTotal, refetch: lerTotal } = useResumo(consulta)
  const { data: recebido, error: erroRecebido, refetch: lerRecebido } = useResumo({ ...consulta, SomenteConfirmados: true })
  const erro = erroTotal ?? erroRecebido
  if (erro) return <Falha erro={erro} aoTentar={() => void Promise.all([lerTotal(), lerRecebido()])} />
  if (!total || !recebido) return <Carregando />
  const { grupos, moeda, receitasCentavos } = total
  const ganhos = grupos
    .map(({ id, nome, receitasCentavos: valor }) => ({ id, nome, valor }))
    .filter(({ valor }) => valor !== 0)
    .toSorted((a, b) => b.valor - a.valor)
  if (ganhos.length === 0) return <Nada>Nenhum ganho neste período.</Nada>
  const numeros = [{ rotulo: 'Já recebido', valor: <Dinheiro centavos={recebido.receitasCentavos} moeda={moeda} /> }]
  if (recebido.receitasCentavos !== receitasCentavos) {
    numeros.push({ rotulo: 'Total com agendados', valor: <Dinheiro centavos={receitasCentavos} moeda={moeda} /> })
  }
  return (
    <>
      <ListaNumeros numeros={numeros} />
      <BarrasGrupos grupos={ganhos} moeda={moeda} aoAbrir={setAberto} />
      <JanelaCategoria consulta={consulta} aberto={aberto} somente="receita" aoFechar={() => setAberto(undefined)} />
    </>
  )
}
