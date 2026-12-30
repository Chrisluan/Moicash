import { EllipsisVerticalIcon, PlusIcon } from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router'
import { toast } from 'sonner'
import { Dinheiro } from '@/componentes/Dinheiro'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { NavegadorMes } from '@/componentes/NavegadorMes'
import { useFiltros } from '@/componentes/useFiltros'
import { type Resumo, useCadastro, useExcluir } from '@/features/cadastros/recursos'
import { FormularioCartao } from '@/features/cartoes/FormularioCartao'
import { type Fatura, useFaturasDoPeriodo } from '@/features/cartoes/useFaturas'
import { usePodeEditar } from '@/features/conta/useAcesso'
import { mensagemDe } from '@/lib/api'
import { formatarData, formatarMes, formatarMoeda, limitesDoMes } from '@/lib/formatos'

type Cartao = Resumo<'cartoes'>

export function PaginaCartoes() {
  const [janela, setJanela] = useState<{ cartao?: Cartao }>()
  const podeEditar = usePodeEditar('cadastros')
  const { mes, mudar } = useFiltros()
  const fechar = () => setJanela(undefined)

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold tracking-tight">Cartões</h1>
        <div className="flex flex-wrap items-center gap-2">
          <NavegadorMes mes={mes} aoMudar={(novo) => mudar('mes', novo)} />
          {podeEditar && (
            <Button variant="outline" onClick={() => setJanela({})}>
              <PlusIcon />
              Adicionar cartão
            </Button>
          )}
        </div>
      </div>
      <Lista mes={mes} podeEditar={podeEditar} aoEditar={(cartao) => setJanela({ cartao })} />
      <JanelaEdicao
        aberta={janela !== undefined}
        aoMudar={fechar}
        titulo={janela?.cartao ? 'Editar cartão' : 'Adicionar cartão'}
        descricao="Compras no dia do fechamento ou depois entram na fatura seguinte."
      >
        <FormularioCartao atual={janela?.cartao} aoSalvar={fechar} />
      </JanelaEdicao>
    </>
  )
}

type PropriedadesLista = { mes: string; podeEditar: boolean; aoEditar: (cartao: Cartao) => void }

function Lista({ mes, podeEditar, aoEditar }: PropriedadesLista) {
  const { data: cartoes, error, isPending, refetch } = useCadastro('cartoes')
  const { mutate: excluir } = useExcluir('cartoes', () => toast.success('Cartão excluído'))
  const { de, ate } = limitesDoMes(mes)
  const { data: faturas } = useFaturasDoPeriodo(de, ate)
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  if (cartoes.length === 0) return <Vazio titulo="Nenhum cartão" descricao="Cadastre um cartão para acompanhar limite e faturas." />

  return (
    <ul className="divide-y rounded-xl border">
      {cartoes.map((cartao) => (
        <li key={cartao.id} className="flex items-center gap-2 p-3 pl-4">
          <Link to={`/cartoes/${cartao.id}?mes=${mes}`} className="flex min-w-0 flex-1 flex-wrap items-center justify-between gap-x-4 gap-y-1">
            <div className="min-w-0">
              <p className="truncate font-medium">{cartao.nome}</p>
              <p className="text-sm text-muted-foreground">
                {cartao.limiteCentavos === null ? 'Sem limite definido' : `Limite ${formatarMoeda(cartao.limiteCentavos, cartao.moeda)}`}
              </p>
            </div>
            {cartao.situacao && (
              <Situacao
                situacao={cartao.situacao}
                moeda={cartao.moeda}
                mes={mes}
                fatura={faturas?.find(({ cartaoId }) => cartaoId === cartao.id)}
                carregando={!faturas}
              />
            )}
          </Link>
          {cartao.arquivada && <Badge variant="outline">Arquivado</Badge>}
          {podeEditar && (
            <DropdownMenu>
              <DropdownMenuTrigger asChild>
                <Button variant="ghost" size="icon" aria-label={`Ações de ${cartao.nome}`}>
                  <EllipsisVerticalIcon />
                </Button>
              </DropdownMenuTrigger>
              <DropdownMenuContent align="end">
                <DropdownMenuItem onSelect={() => aoEditar(cartao)}>Editar</DropdownMenuItem>
                <DropdownMenuItem
                  variant="destructive"
                  onSelect={() => excluir(cartao, { onError: (erro) => toast.error(mensagemDe(erro)) })}
                >
                  Excluir
                </DropdownMenuItem>
              </DropdownMenuContent>
            </DropdownMenu>
          )}
        </li>
      ))}
    </ul>
  )
}

type PropriedadesSituacao = {
  situacao: NonNullable<Cartao['situacao']>
  moeda: string
  mes: string
  fatura: Fatura | undefined
  carregando: boolean
}

function Situacao({ situacao, moeda, mes, fatura, carregando }: PropriedadesSituacao) {
  const { disponivelCentavos, faturaAtual } = situacao
  // Nas faturas futuras o saldo anterior ainda pertence à fatura em andamento; somá-lo contaria duas vezes.
  const futura = fatura !== undefined && fatura.competencia > faturaAtual.competencia
  return (
    <div className="tabular-nums sm:text-right">
      {fatura ? (
        <p className="font-medium">
          <Dinheiro centavos={futura ? fatura.lancadoCentavos : fatura.totalCentavos} moeda={moeda} saida />
          <span className="font-normal text-muted-foreground">
            {futura ? ' previsto para ' : ' vence em '}
            {formatarData(fatura.vencimento)}
          </span>
        </p>
      ) : (
        !carregando && <p className="text-sm text-muted-foreground">Sem fatura em {formatarMes(mes)}</p>
      )}
      {disponivelCentavos !== null && (
        <p className="text-sm text-muted-foreground">{formatarMoeda(disponivelCentavos, moeda)} disponível hoje</p>
      )}
    </div>
  )
}
