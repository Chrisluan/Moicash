import { useInfiniteQuery } from '@tanstack/react-query'
import { PlusIcon } from 'lucide-react'
import { useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { Seletor } from '@/componentes/Seletor'
import { useFiltros } from '@/componentes/useFiltros'
import { usePodeEditar } from '@/features/conta/useAcesso'
import { FormularioProposta } from '@/features/propostas/FormularioProposta'
import { opcoesSituacao, rotuloSituacao } from '@/features/propostas/situacoes'
import { api, exigir } from '@/lib/api'
import { formatarData, formatarMoeda } from '@/lib/formatos'

export function PaginaPropostas() {
  const { ler, mudar } = useFiltros()
  const [aberta, setAberta] = useState(false)
  const navegar = useNavigate()
  const podeEditar = usePodeEditar('lancamentos')
  const situacao = ler('situacao')

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold tracking-tight">Propostas e vendas</h1>
        {podeEditar && (
          <Button variant="outline" onClick={() => setAberta(true)}>
            <PlusIcon />
            Nova proposta
          </Button>
        )}
      </div>
      <div className="sm:w-64">
        <Seletor rotulo="Situação" valor={situacao} aoMudar={(valor) => mudar('situacao', valor)} opcoes={opcoesSituacao} vazio="Todas" />
      </div>
      <Lista situacao={situacao} />
      <JanelaEdicao aberta={aberta} aoMudar={setAberta} titulo="Nova proposta" descricao="Descreva o que será entregue e por quanto.">
        <FormularioProposta aoSalvar={({ id }) => void navegar(`/propostas/${id}`)} />
      </JanelaEdicao>
    </>
  )
}

function Lista({ situacao }: { situacao: string }) {
  const { data, error, isPending, refetch, hasNextPage, fetchNextPage, isFetchingNextPage } = useInfiniteQuery({
    queryKey: ['propostas', 'lista', situacao],
    queryFn: ({ pageParam, signal }) =>
      exigir(api.GET('/api/propostas', { signal, params: { query: { Cursor: pageParam, Situacao: situacao || undefined } } })),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (pagina) => pagina.proximo ?? undefined,
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const propostas = data.pages.flatMap((pagina) => pagina.itens)
  if (propostas.length === 0) {
    return <Vazio titulo="Nenhuma proposta" descricao="Envie propostas aos clientes e transforme as aceitas em venda com parcelas a receber." />
  }

  return (
    <>
      <ul className="divide-y rounded-xl border">
        {propostas.map((proposta) => (
          <li key={proposta.id}>
            <Link to={`/propostas/${proposta.id}`} className="flex flex-wrap items-center justify-between gap-x-4 gap-y-1 p-4">
              <div className="min-w-0">
                <p className="truncate font-medium">
                  {proposta.numero}. {proposta.titulo}
                </p>
                <p className="truncate text-sm text-muted-foreground">
                  {proposta.contato} · {formatarData(proposta.data)}
                </p>
              </div>
              <div className="flex items-center gap-3">
                <Badge variant="outline">{rotuloSituacao(proposta)}</Badge>
                <span className="font-medium tabular-nums">{formatarMoeda(proposta.totalCentavos)}</span>
              </div>
            </Link>
          </li>
        ))}
      </ul>
      {hasNextPage && (
        <Button variant="outline" disabled={isFetchingNextPage} onClick={() => void fetchNextPage()}>
          Carregar mais
        </Button>
      )}
    </>
  )
}
