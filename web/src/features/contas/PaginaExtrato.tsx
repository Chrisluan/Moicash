import { useInfiniteQuery } from '@tanstack/react-query'
import { EllipsisVerticalIcon } from 'lucide-react'
import { Link, useParams } from 'react-router'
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
import { NavegadorMes } from '@/componentes/NavegadorMes'
import { useFiltros } from '@/componentes/useFiltros'
import { useCadastro } from '@/features/cadastros/recursos'
import { usePodeEditar } from '@/features/conta/useAcesso'
import { useSaldos } from '@/features/contas/useSaldos'
import { SeloStatus } from '@/features/lancamentos/SeloStatus'
import { useAcaoLancamento, useReordenar } from '@/features/lancamentos/useLancamentos'
import { PaginaNaoEncontrada } from '@/layout/PaginaNaoEncontrada'
import { api, type Esquemas, exigir } from '@/lib/api'
import { formatarData, formatarMoeda, limitesDoMes, corDoValor } from '@/lib/formatos'

type Linha = Esquemas['LinhaExtrato']

export function PaginaExtrato() {
  const { id = '' } = useParams()
  const { mes, mudar } = useFiltros()
  const { data: contas, error, isPending, refetch } = useCadastro('contas')
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const conta = contas.find((c) => c.id === id)
  if (!conta) return <PaginaNaoEncontrada />

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="min-w-0 truncate text-2xl font-semibold tracking-tight">{conta.nome}</h1>
        <div className="flex flex-wrap items-center gap-2">
          <NavegadorMes mes={mes} aoMudar={(novo) => mudar('mes', novo)} />
          <Button variant="outline" asChild>
            <Link to={`/contas/${id}/conciliar`}>Conciliar</Link>
          </Button>
        </div>
      </div>
      <Linhas contaId={id} moeda={conta.moeda} mes={mes} />
    </>
  )
}

function Linhas({ contaId, moeda, mes }: { contaId: string; moeda: string; mes: string }) {
  const { de, ate } = limitesDoMes(mes)
  const podeEditar = usePodeEditar('lancamentos')
  const { data, error, isPending, refetch, hasNextPage, fetchNextPage, isFetchingNextPage } = useInfiniteQuery({
    queryKey: ['extrato', contaId, mes],
    queryFn: ({ pageParam, signal }) =>
      exigir(
        api.GET('/api/contas/{id}/extrato', {
          signal,
          params: { path: { id: contaId }, query: { De: de, Ate: ate, Cursor: pageParam } },
        }),
      ),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (pagina) => pagina.proximo ?? undefined,
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />

  const linhas = data.pages.flatMap((pagina) => pagina.itens)
  const inicial = data.pages[0]
  return (
    <>
      <div className="flex flex-col gap-2 rounded-xl border p-4 text-sm">
        <p className="flex flex-wrap justify-between gap-2">
          <span className="text-muted-foreground">Saldo anterior</span>
          <span className="font-medium tabular-nums">
            <Dinheiro centavos={inicial.saldoAnteriorConfirmadoCentavos} moeda={moeda} />
          </span>
        </p>
        <PrevisaoDoMes contaId={contaId} moeda={moeda} ate={ate} />
      </div>
      {linhas.length === 0 ? (
        <Vazio titulo="Sem movimento" descricao="Não há lançamentos desta conta neste mês." />
      ) : (
        <ul className="divide-y rounded-xl border">
          {linhas.map((linha, indice) => (
            <LinhaDoExtrato
              key={linha.id}
              linha={linha}
              moeda={moeda}
              contaId={contaId}
              podeEditar={podeEditar}
              doDia={linhas.filter((outra) => outra.dataOriginal === linha.dataOriginal && outra.data === linha.data)}
              mostrarData={linhas[indice - 1]?.data !== linha.data}
            />
          ))}
        </ul>
      )}
      {hasNextPage && (
        <Button variant="outline" disabled={isFetchingNextPage} onClick={() => void fetchNextPage()}>
          Carregar mais
        </Button>
      )}
    </>
  )
}

function PrevisaoDoMes({ contaId, moeda, ate }: { contaId: string; moeda: string; ate: string }) {
  const { data } = useSaldos(ate)
  const saldo = data?.contas.find((outra) => outra.contaId === contaId)
  if (!saldo) return null
  return (
    <p className="flex flex-wrap justify-between gap-2">
      <span className="text-muted-foreground">Previsto em {formatarData(ate)}</span>
      <span className="font-medium tabular-nums">
        <Dinheiro centavos={saldo.projetadoCentavos} moeda={moeda} />
      </span>
    </p>
  )
}

type PropriedadesLinha = {
  linha: Linha
  moeda: string
  contaId: string
  podeEditar: boolean
  doDia: Linha[]
  mostrarData: boolean
}

function LinhaDoExtrato({ linha, moeda, contaId, podeEditar, doDia, mostrarData }: PropriedadesLinha) {
  return (
    <li className="flex flex-col gap-1 p-3 pl-4">
      {mostrarData && <p className="text-sm text-muted-foreground">{formatarData(linha.data)}</p>}
      <div className="flex items-center gap-2">
        <div className="min-w-0 flex-1">
          <p className="truncate font-medium">{linha.descricao}</p>
          <div className="flex flex-wrap items-center gap-2 text-sm text-muted-foreground">
            {linha.lancamentoId ? <SeloStatus status={linha.status} /> : <Badge variant="outline">Previsto</Badge>}
            {linha.data !== linha.dataOriginal && `Venceu em ${formatarData(linha.dataOriginal)}`}
          </div>
        </div>
        <div className="text-right tabular-nums">
          <p className="font-medium">
            <Dinheiro centavos={linha.valorCentavos} moeda={moeda} comSinal />
          </p>
          <p className={`text-sm ${corDoValor(linha.saldoProjetadoCentavos) || 'text-muted-foreground'}`}>Saldo {formatarMoeda(linha.saldoProjetadoCentavos, moeda)}</p>
        </div>
        {podeEditar && linha.lancamentoId && <Acoes linha={linha} id={linha.lancamentoId} contaId={contaId} doDia={doDia} />}
      </div>
    </li>
  )
}

function Acoes({ linha, id, contaId, doDia }: { linha: Linha; id: string; contaId: string; doDia: Linha[] }) {
  const { mutate: agir } = useAcaoLancamento()
  const { mutate: reordenar } = useReordenar()
  const alvo = { id, rev: linha.rev }
  const ids = [...new Set(doDia.flatMap(({ lancamentoId }) => lancamentoId ?? []))]
  const posicao = ids.indexOf(id)
  const mover = (passo: number) => reordenar(ids.with(posicao, ids[posicao + passo]).with(posicao + passo, id))
  const conciliado = linha.status === 'conciliado'
  const confirmado = linha.status === 'confirmado'

  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button variant="ghost" size="icon" aria-label={`Ações de ${linha.descricao}`}>
          <EllipsisVerticalIcon />
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end">
        {!conciliado && !confirmado && (
          <DropdownMenuItem onSelect={() => agir({ acao: 'confirmar', ...alvo })}>Confirmar</DropdownMenuItem>
        )}
        {(conciliado || confirmado) && (
          <DropdownMenuItem onSelect={() => agir({ acao: 'conciliar', contaId, conciliado: !conciliado, ...alvo })}>
            {conciliado ? 'Desfazer conciliação' : 'Conciliar'}
          </DropdownMenuItem>
        )}
        <DropdownMenuItem disabled={posicao === 0} onSelect={() => mover(-1)}>
          Subir no dia
        </DropdownMenuItem>
        <DropdownMenuItem disabled={posicao === ids.length - 1} onSelect={() => mover(1)}>
          Descer no dia
        </DropdownMenuItem>
      </DropdownMenuContent>
    </DropdownMenu>
  )
}
