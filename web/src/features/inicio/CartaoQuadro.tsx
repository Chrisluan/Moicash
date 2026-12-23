import type { UseQueryResult } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { Button } from '@/components/ui/button'
import { Card, CardAction, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Carregando, Falha } from '@/componentes/Estados'
import type { Quadro } from '@/features/avisos/usePreferencias'
import { useCadastro } from '@/features/cadastros/recursos'
import { useSaldos } from '@/features/contas/useSaldos'
import { quadros } from '@/features/inicio/quadros'
import { Andamento } from '@/features/metas/Andamento'
import { BarrasGrupos } from '@/features/relatorios/BarrasGrupos'
import { GraficoReceitasDespesas } from '@/features/relatorios/GraficosMensais'
import { ListaNumeros } from '@/features/relatorios/Numeros'
import { useAcompanhamento, useMoedas, usePendencias, useResumo } from '@/features/relatorios/useRelatorios'
import { numerosPendencias } from '@/features/relatorios/numerosPendencias'
import { ListaPendencias } from '@/features/relatorios/VisaoPendencias'
import { deslocarMes, formatarData, formatarMoeda, hojeIso, limitesDoMes } from '@/lib/formatos'

const MAXIMO = 5
const mesAtual = () => hojeIso().slice(0, 7)

const conteudos: Record<Quadro, () => ReactNode> = {
  saldos: Saldos,
  pendencias: Pendencias,
  faturas: Faturas,
  metas: Metas,
  evolucao: Evolucao,
  categorias: Categorias,
}

export function CartaoQuadro({ quadro }: { quadro: Quadro }) {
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
            <Link to={caminho} aria-label={`Ver ${titulo}`}>
              Ver tudo
            </Link>
          </Button>
        </CardAction>
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        <Conteudo />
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

function Nada({ children }: { children: string }) {
  return <p className="text-sm text-muted-foreground">{children}</p>
}

function Saldos() {
  return (
    <Dados consulta={useSaldos()}>
      {({ ate, totais }) =>
        totais.map(({ moeda, confirmadoCentavos, projetadoCentavos }) => (
          <ListaNumeros
            key={moeda}
            numeros={[
              { rotulo: 'Hoje', valor: formatarMoeda(confirmadoCentavos, moeda) },
              { rotulo: `Projetado até ${formatarData(ate)}`, valor: formatarMoeda(projetadoCentavos, moeda) },
            ]}
          />
        ))
      }
    </Dados>
  )
}

function Pendencias() {
  const { data, error, refetch } = usePendencias({ Limite: MAXIMO })
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  if (!data) return <Carregando />
  const [{ itens, totais }] = data.pages
  if (itens.length === 0) return <Nada>Nada pendente até o fim do mês.</Nada>
  return (
    <>
      {totais.map((total) => (
        <ListaNumeros key={total.moeda} numeros={numerosPendencias(total)} />
      ))}
      <ListaPendencias itens={itens} />
    </>
  )
}

function Faturas() {
  return (
    <Dados consulta={useCadastro('cartoes')}>
      {(cartoes) => {
        const abertos = cartoes.flatMap(({ situacao, arquivada, ...cartao }) =>
          situacao && !arquivada ? [{ ...cartao, fatura: situacao.faturaAtual }] : [],
        )
        if (abertos.length === 0) return <Nada>Nenhum cartão cadastrado.</Nada>
        return (
          <ul className="divide-y rounded-xl border">
            {abertos.map(({ id, nome, moeda, fatura }) => (
              <li key={id}>
                <Link to={`/cartoes/${id}`} className="flex items-center justify-between gap-2 p-3">
                  <div className="min-w-0">
                    <p className="truncate font-medium">{nome}</p>
                    <p className="text-sm text-muted-foreground">Vence em {formatarData(fatura.vencimento)}</p>
                  </div>
                  <span className="font-medium whitespace-nowrap tabular-nums">{formatarMoeda(fatura.totalCentavos, moeda)}</span>
                </Link>
              </li>
            ))}
          </ul>
        )
      }}
    </Dados>
  )
}

function Metas() {
  const { de, ate } = limitesDoMes(mesAtual())
  return (
    <Dados consulta={useAcompanhamento(de, ate)}>
      {(metas) =>
        metas.length === 0 ? (
          <Nada>Nenhuma meta neste mês.</Nada>
        ) : (
          metas.slice(0, MAXIMO).map((meta) => <Andamento key={meta.id} meta={meta} />)
        )
      }
    </Dados>
  )
}

function Evolucao() {
  const { principal } = useMoedas()
  const { de } = limitesDoMes(deslocarMes(mesAtual(), -5))
  const { ate } = limitesDoMes(mesAtual())
  return (
    <Dados consulta={useResumo({ De: de, Ate: ate, Moeda: principal })}>
      {({ grupos, meses, moeda }) =>
        grupos.length === 0 ? <Nada>Sem movimento nos últimos seis meses.</Nada> : <GraficoReceitasDespesas meses={meses} moeda={moeda} />
      }
    </Dados>
  )
}

function Categorias() {
  const { principal } = useMoedas()
  const { de, ate } = limitesDoMes(mesAtual())
  return (
    <Dados consulta={useResumo({ De: de, Ate: ate, Moeda: principal, Agrupar: 'categoria' })}>
      {({ grupos, moeda }) => {
        const gastos = grupos
          .filter(({ despesasCentavos }) => despesasCentavos < 0)
          .toSorted((a, b) => a.despesasCentavos - b.despesasCentavos)
          .slice(0, MAXIMO)
        return gastos.length === 0 ? <Nada>Nenhum gasto neste mês.</Nada> : <BarrasGrupos grupos={gastos} moeda={moeda} />
      }}
    </Dados>
  )
}
