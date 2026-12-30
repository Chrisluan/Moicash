import { useState } from 'react'
import { useParams } from 'react-router'
import { Dinheiro } from '@/componentes/Dinheiro'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Confirmacao } from '@/componentes/Confirmacao'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { NavegadorMes } from '@/componentes/NavegadorMes'
import { useFiltros } from '@/componentes/useFiltros'
import { type Resumo, useCadastro } from '@/features/cadastros/recursos'
import { FormularioFechamento } from '@/features/cartoes/FormularioFechamento'
import { FormularioPagamento } from '@/features/cartoes/FormularioPagamento'
import { type Fatura, useFatura, useReabrir } from '@/features/cartoes/useFaturas'
import { usePodeEditar } from '@/features/conta/useAcesso'
import { ListaLancamentos } from '@/features/lancamentos/ListaLancamentos'
import { PaginaNaoEncontrada } from '@/layout/PaginaNaoEncontrada'
import { formatarData, hojeIso } from '@/lib/formatos'

export function PaginaCartao() {
  const { id } = useParams()
  const { mes, ler, mudar } = useFiltros()
  const { data: cartoes, error, isPending, refetch } = useCadastro('cartoes')
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const cartao = cartoes.find((c) => c.id === id)
  if (!cartao) return <PaginaNaoEncontrada />

  const atual = (cartao.situacao?.faturaAtual.competencia ?? hojeIso()).slice(0, 7)
  const primeira = cartao.primeiraFatura.slice(0, 7)
  const escolhido = ler('mes') ? mes : atual
  const visivel = escolhido < primeira ? primeira : escolhido
  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="min-w-0 truncate text-2xl font-semibold tracking-tight">{cartao.nome}</h1>
        <NavegadorMes mes={visivel} minimo={primeira} aoMudar={(novo) => mudar('mes', novo)} />
      </div>
      <FaturaDoMes key={visivel} cartao={cartao} competencia={`${visivel}-01`} />
    </>
  )
}

type PropriedadesFatura = { cartao: Resumo<'cartoes'>; competencia: string }

function FaturaDoMes({ cartao, competencia }: PropriedadesFatura) {
  const podeEditar = usePodeEditar('lancamentos')
  const { data: fatura, error, isPending, refetch } = useFatura(cartao.id, competencia)
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />

  return (
    <>
      <Resumido fatura={fatura} moeda={cartao.moeda} />
      {podeEditar && <Acoes cartao={cartao} fatura={fatura} />}
      {fatura.id ? (
        <ListaLancamentos filtros={{ FaturaId: fatura.id }} vazio="Não há compras nem pagamentos nesta fatura." />
      ) : (
        <Vazio titulo="Nenhum lançamento" descricao="Não há compras nem pagamentos nesta fatura." />
      )}
    </>
  )
}

function Resumido({ fatura, moeda }: { fatura: Fatura; moeda: string }) {
  const numeros = [
    { rotulo: 'Saldo anterior', valor: fatura.saldoAnteriorCentavos, saida: true },
    { rotulo: 'Compras', valor: fatura.lancadoCentavos, saida: true },
    { rotulo: 'Total', valor: fatura.totalCentavos, saida: true },
    { rotulo: 'Pago', valor: fatura.pagoCentavos, saida: false },
    { rotulo: 'Pagamento agendado', valor: fatura.agendadoCentavos, saida: false },
    { rotulo: 'Falta pagar', valor: fatura.restanteCentavos, saida: true },
  ]
  return (
    <Card>
      <CardContent className="flex flex-col gap-4">
        <p className="flex flex-wrap items-center gap-2 text-sm text-muted-foreground">
          <Badge variant={fatura.estado === 'fechada' ? 'secondary' : 'outline'}>
            {fatura.estado === 'fechada' ? 'Fechada' : 'Aberta'}
          </Badge>
          Fecha em {formatarData(fatura.fechamento)} e vence em {formatarData(fatura.vencimento)}
        </p>
        <dl className="grid grid-cols-2 gap-4 sm:grid-cols-3">
          {numeros.map(({ rotulo, valor, saida }) => (
            <div key={rotulo} className="min-w-0">
              <dt className="text-sm text-muted-foreground">{rotulo}</dt>
              <dd className="text-lg font-semibold tabular-nums">
                <Dinheiro centavos={valor} moeda={moeda} saida={saida} />
              </dd>
            </div>
          ))}
        </dl>
      </CardContent>
    </Card>
  )
}

function Acoes({ cartao, fatura }: { cartao: Resumo<'cartoes'>; fatura: Fatura }) {
  const [janela, setJanela] = useState<'fechar' | 'pagar'>()
  const { mutate: reabrir, isPending } = useReabrir(fatura)
  const fechar = () => setJanela(undefined)

  return (
    <div className="flex flex-wrap gap-2 empty:hidden">
      {fatura.podeFechar && <Button onClick={() => setJanela('fechar')}>Fechar fatura</Button>}
      {fatura.restanteCentavos > 0 && (
        <Button variant="outline" onClick={() => setJanela('pagar')}>
          Registrar pagamento
        </Button>
      )}
      {fatura.podeReabrir && (
        <Confirmacao
          gatilho={
            <Button variant="outline" disabled={isPending}>
              Reabrir fatura
            </Button>
          }
          titulo="Reabrir fatura"
          descricao="As compras voltam a aceitar alterações. O pagamento já registrado continua."
          acao="Reabrir"
          aoConfirmar={() => reabrir()}
        />
      )}
      <JanelaEdicao
        aberta={janela === 'fechar'}
        aoMudar={fechar}
        titulo="Fechar fatura"
        descricao="Confira o valor com o da fatura recebida do banco. As compras ainda não confirmadas serão confirmadas."
      >
        <FormularioFechamento cartao={cartao} fatura={fatura} aoSalvar={fechar} />
      </JanelaEdicao>
      <JanelaEdicao
        aberta={janela === 'pagar'}
        aoMudar={fechar}
        titulo="Registrar pagamento"
        descricao="O que faltar pagar passa para a fatura seguinte."
      >
        <FormularioPagamento cartao={cartao} fatura={fatura} aoSalvar={fechar} />
      </JanelaEdicao>
    </div>
  )
}
