import { useInfiniteQuery, useMutation, useQueryClient } from '@tanstack/react-query'
import { BellIcon } from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router'
import { toast } from 'sonner'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Sheet, SheetContent, SheetDescription, SheetHeader, SheetTitle, SheetTrigger } from '@/components/ui/sheet'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { api, exigir, mensagemDe } from '@/lib/api'
import { formatarData } from '@/lib/formatos'

const INTERVALO = 5 * 60 * 1000
const queryKey = ['notificacoes']

function useNotificacoes() {
  return useInfiniteQuery({
    queryKey,
    queryFn: ({ pageParam, signal }) =>
      exigir(api.GET('/api/notificacoes', { signal, params: { query: { cursor: pageParam } } })),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (pagina) => pagina.proximo ?? undefined,
    refetchInterval: INTERVALO,
  })
}

export function Sino() {
  const [aberto, setAberto] = useState(false)
  const { data } = useNotificacoes()
  const naoLidas = data?.pages[0].naoLidas ?? 0
  return (
    <Sheet open={aberto} onOpenChange={setAberto}>
      <SheetTrigger asChild>
        <Button
          variant="ghost"
          size="icon"
          className="relative"
          aria-label={naoLidas > 0 ? `Avisos, ${naoLidas} não lidos` : 'Avisos'}
        >
          <BellIcon />
          {naoLidas > 0 && <span className="absolute top-1.5 right-1.5 size-2 rounded-full bg-destructive" />}
        </Button>
      </SheetTrigger>
      <SheetContent>
        <SheetHeader>
          <SheetTitle>Avisos</SheetTitle>
          <SheetDescription>Vencimentos deste espaço.</SheetDescription>
        </SheetHeader>
        <div className="flex flex-col gap-4 overflow-y-auto px-4 pb-4">
          <Lista naoLidas={naoLidas} aoNavegar={() => setAberto(false)} />
        </div>
      </SheetContent>
    </Sheet>
  )
}

function Lista({ naoLidas, aoNavegar }: { naoLidas: number; aoNavegar: () => void }) {
  const consultas = useQueryClient()
  const { data, error, refetch, hasNextPage, fetchNextPage, isFetchingNextPage } = useNotificacoes()
  const { mutate: lerTodas, isPending } = useMutation({
    mutationFn: () => exigir(api.POST('/api/notificacoes/ler-todas')),
    onSuccess: () => consultas.invalidateQueries({ queryKey }),
    onError: (erro) => toast.error(mensagemDe(erro)),
  })
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  if (!data) return <Carregando />
  const avisos = data.pages.flatMap((pagina) => pagina.itens)
  if (avisos.length === 0) return <Vazio titulo="Nenhum aviso" descricao="Os vencimentos próximos aparecem aqui." />

  return (
    <>
      <div className="flex flex-wrap gap-2">
        <Button asChild variant="outline" size="sm" onClick={aoNavegar}>
          <Link to="/relatorios/pendencias">Ver pendências</Link>
        </Button>
        {naoLidas > 0 && (
          <Button variant="outline" size="sm" disabled={isPending} onClick={() => lerTodas()}>
            Marcar como lidos
          </Button>
        )}
      </div>
      <ul className="divide-y rounded-xl border">
        {avisos.map(({ id, titulo, texto, data: dia, lida }) => (
          <li key={id} className="flex flex-col gap-1 p-3">
            <div className="flex items-start justify-between gap-2">
              <p className="font-medium">{titulo}</p>
              {!lida && <Badge>Novo</Badge>}
            </div>
            <p className="text-sm break-words whitespace-pre-line">{texto}</p>
            <p className="text-sm text-muted-foreground">{formatarData(dia)}</p>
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
