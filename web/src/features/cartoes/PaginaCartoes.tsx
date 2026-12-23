import { EllipsisVerticalIcon, PlusIcon } from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router'
import { toast } from 'sonner'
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
import { type Resumo, useCadastro, useExcluir } from '@/features/cadastros/recursos'
import { FormularioCartao } from '@/features/cartoes/FormularioCartao'
import { usePodeEditar } from '@/features/conta/useAcesso'
import { mensagemDe } from '@/lib/api'
import { formatarData, formatarMoeda } from '@/lib/formatos'

type Cartao = Resumo<'cartoes'>

export function PaginaCartoes() {
  const [janela, setJanela] = useState<{ cartao?: Cartao }>()
  const podeEditar = usePodeEditar('cadastros')
  const fechar = () => setJanela(undefined)

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold tracking-tight">Cartões</h1>
        {podeEditar && (
          <Button variant="outline" onClick={() => setJanela({})}>
            <PlusIcon />
            Adicionar cartão
          </Button>
        )}
      </div>
      <Lista podeEditar={podeEditar} aoEditar={(cartao) => setJanela({ cartao })} />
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

function Lista({ podeEditar, aoEditar }: { podeEditar: boolean; aoEditar: (cartao: Cartao) => void }) {
  const { data: cartoes, error, isPending, refetch } = useCadastro('cartoes')
  const { mutate: excluir } = useExcluir('cartoes', () => toast.success('Cartão excluído'))
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  if (cartoes.length === 0) return <Vazio titulo="Nenhum cartão" descricao="Cadastre um cartão para acompanhar limite e faturas." />

  return (
    <ul className="divide-y rounded-xl border">
      {cartoes.map((cartao) => (
        <li key={cartao.id} className="flex items-center gap-2 p-3 pl-4">
          <Link to={`/cartoes/${cartao.id}`} className="flex min-w-0 flex-1 flex-wrap items-center justify-between gap-x-4 gap-y-1">
            <div className="min-w-0">
              <p className="truncate font-medium">{cartao.nome}</p>
              <p className="text-sm text-muted-foreground">
                {cartao.limiteCentavos === null ? 'Sem limite definido' : `Limite ${formatarMoeda(cartao.limiteCentavos, cartao.moeda)}`}
              </p>
            </div>
            {cartao.situacao && <Situacao situacao={cartao.situacao} moeda={cartao.moeda} />}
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

function Situacao({ situacao, moeda }: { situacao: NonNullable<Cartao['situacao']>; moeda: string }) {
  const { disponivelCentavos, faturaAtual } = situacao
  return (
    <div className="tabular-nums sm:text-right">
      <p className="font-medium">
        {formatarMoeda(faturaAtual.totalCentavos, moeda)}
        <span className="font-normal text-muted-foreground"> vence em {formatarData(faturaAtual.vencimento)}</span>
      </p>
      {disponivelCentavos !== null && (
        <p className="text-sm text-muted-foreground">{formatarMoeda(disponivelCentavos, moeda)} disponível</p>
      )}
    </div>
  )
}
