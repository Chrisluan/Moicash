import { useInfiniteQuery } from '@tanstack/react-query'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { api, type Esquemas, exigir } from '@/lib/api'
import { formatarDataHora } from '@/lib/formatos'

const acoes: Record<Esquemas['AcaoAuditoria'], string> = { criar: 'Criou', editar: 'Editou', excluir: 'Excluiu' }
const entidades: Record<string, string> = { membro: 'membro', convite: 'convite', tag: 'tag', conta: 'conta', cartao: 'cartão', fatura: 'fatura', categoria: 'categoria', centro: 'centro', projeto: 'projeto', contato: 'contato', lancamento: 'lançamento', lancamento_item: 'item de lançamento', recorrencia: 'recorrência', meta: 'meta', anexo: 'anexo' }

export function PaginaAuditoria() {
  return (
    <>
      <h1 className="text-2xl font-semibold tracking-tight">Auditoria</h1>
      <Registros />
    </>
  )
}

function Registros() {
  const { data, error, isPending, refetch, hasNextPage, fetchNextPage, isFetchingNextPage } = useInfiniteQuery({
    queryKey: ['auditoria'],
    queryFn: ({ pageParam }) => exigir(api.GET('/api/auditoria', { params: { query: { Cursor: pageParam } } })),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (pagina) => pagina.proximo ?? undefined,
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const registros = data.pages.flatMap((pagina) => pagina.itens)
  if (registros.length === 0) return <Vazio titulo="Nada registrado" descricao="As alterações deste espaço aparecem aqui." />

  return (
    <>
      <ul className="divide-y rounded-xl border">
        {registros.map((registro) => (
          <Registro key={registro.id} registro={registro} />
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

function Registro({ registro }: { registro: Esquemas['RegistroResumo'] }) {
  const { acao, antes, depois, criadoEm, entidade, ip, usuario } = registro
  return (
    <li className="flex flex-col gap-2 p-4">
      <div className="flex flex-wrap items-center gap-2">
        <Badge variant="secondary">
          {acoes[acao]} {entidades[entidade] ?? entidade}
        </Badge>
        <span className="font-medium">{usuario ?? 'Sistema'}</span>
        <span className="text-sm text-muted-foreground">
          {formatarDataHora(criadoEm)}
          {ip && ` · ${ip}`}
        </span>
      </div>
      <details className="text-sm">
        <summary className="cursor-pointer text-muted-foreground">Ver detalhes</summary>
        <div className="mt-2 grid gap-2 md:grid-cols-2">
          <Valores titulo="Antes" valores={antes} />
          <Valores titulo="Depois" valores={depois} />
        </div>
      </details>
    </li>
  )
}

function Valores({ titulo, valores }: { titulo: string; valores: unknown }) {
  if (!valores) return null
  return (
    <div className="min-w-0">
      <p className="font-medium">{titulo}</p>
      <pre className="overflow-x-auto rounded-md bg-muted p-2 text-xs">{JSON.stringify(valores, null, 2)}</pre>
    </div>
  )
}
