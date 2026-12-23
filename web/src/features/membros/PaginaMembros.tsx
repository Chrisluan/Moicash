import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toast } from 'sonner'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Confirmacao } from '@/componentes/Confirmacao'
import { Carregando, Falha } from '@/componentes/Estados'
import { usePerfil } from '@/features/conta/usePerfil'
import { EditarMembro } from '@/features/membros/EditarMembro'
import { NovoConvite } from '@/features/membros/NovoConvite'
import { type Papel, papeisAtribuiveis, rotulosPapel } from '@/features/membros/papeis'
import { api, type Esquemas, exigir, mensagemDe } from '@/lib/api'
import { formatarDataHora } from '@/lib/formatos'

export function PaginaMembros() {
  const { data: perfil } = usePerfil()
  const papel = perfil?.espacoAtual?.papel ?? 'leitor'

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold tracking-tight">Membros</h1>
        <NovoConvite autor={papel} />
      </div>
      <ListaMembros papel={papel} usuarioId={perfil?.usuarioId} />
      <ListaConvites />
    </>
  )
}

function ListaMembros({ papel, usuarioId }: { papel: Papel; usuarioId?: string }) {
  const { data, error, isPending, refetch, hasNextPage, fetchNextPage } = useInfiniteQuery({
    queryKey: ['membros'],
    queryFn: ({ pageParam }) => exigir(api.GET('/api/membros', { params: { query: { Cursor: pageParam } } })),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (pagina) => pagina.proximo ?? undefined,
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />

  return (
    <>
      <ul className="divide-y rounded-xl border">
        {data.pages
          .flatMap((pagina) => pagina.itens)
          .map((membro) => (
            <LinhaMembro key={membro.id} membro={membro} papel={papel} proprio={membro.usuarioId === usuarioId} />
          ))}
      </ul>
      {hasNextPage && (
        <Button variant="outline" onClick={() => void fetchNextPage()}>
          Carregar mais
        </Button>
      )}
    </>
  )
}

type PropriedadesLinha = { membro: Esquemas['MembroResumo']; papel: Papel; proprio: boolean }

function LinhaMembro({ membro, papel, proprio }: PropriedadesLinha) {
  const consultas = useQueryClient()
  const { mutate: remover } = useMutation({
    mutationFn: () =>
      exigir(
        api.DELETE('/api/membros/{id}', {
          params: { path: { id: membro.id }, header: { 'If-Match': `"${membro.rev}"` } },
        }),
      ),
    onSuccess: () => consultas.resetQueries(),
    onError: (erro) => toast.error(mensagemDe(erro)),
  })
  const podeAlterar = papeisAtribuiveis(papel).includes(membro.papel)

  return (
    <li className="flex flex-wrap items-center gap-3 p-4">
      <div className="min-w-0 flex-1 basis-40">
        <p className="truncate font-medium">
          {membro.nome}
          {proprio && ' (você)'}
        </p>
        <p className="truncate text-sm text-muted-foreground">{membro.email}</p>
      </div>
      <Badge variant="secondary">{rotulosPapel[membro.papel]}</Badge>
      {podeAlterar && <EditarMembro membro={membro} autor={papel} />}
      {(podeAlterar || proprio) && (
        <Confirmacao
          gatilho={
            <Button variant="ghost" size="sm">
              {proprio ? 'Sair do espaço' : 'Remover'}
            </Button>
          }
          titulo={proprio ? 'Sair do espaço?' : `Remover ${membro.nome}?`}
          descricao="O acesso termina na hora. Para voltar, será preciso um novo convite."
          acao={proprio ? 'Sair' : 'Remover'}
          aoConfirmar={() => remover()}
        />
      )}
    </li>
  )
}

function ListaConvites() {
  const consultas = useQueryClient()
  const { data } = useQuery({
    queryKey: ['convites'],
    queryFn: ({ signal }) => exigir(api.GET('/api/convites', { signal })),
  })
  const { mutate: cancelar } = useMutation({
    mutationFn: (id: string) => exigir(api.DELETE('/api/convites/{id}', { params: { path: { id } } })),
    onSuccess: () => consultas.invalidateQueries({ queryKey: ['convites'] }),
    onError: (erro) => toast.error(mensagemDe(erro)),
  })
  if (!data?.length) return null

  return (
    <section className="flex flex-col gap-2">
      <h2 className="font-medium">Convites pendentes</h2>
      <ul className="divide-y rounded-xl border">
        {data.map(({ id, email, papel, expiraEm }) => (
          <li key={id} className="flex flex-wrap items-center gap-3 p-4">
            <div className="min-w-0 flex-1 basis-40">
              <p className="truncate font-medium">{email}</p>
              <p className="text-sm text-muted-foreground">Expira em {formatarDataHora(expiraEm)}</p>
            </div>
            <Badge variant="secondary">{rotulosPapel[papel]}</Badge>
            <Button variant="ghost" size="sm" onClick={() => cancelar(id)}>
              Cancelar convite
            </Button>
          </li>
        ))}
      </ul>
    </section>
  )
}
