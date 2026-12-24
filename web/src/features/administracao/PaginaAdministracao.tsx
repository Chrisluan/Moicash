import { useInfiniteQuery, useQuery } from '@tanstack/react-query'
import { useDeferredValue, useState } from 'react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { FormularioAssinatura } from '@/features/administracao/FormularioAssinatura'
import { FormularioPlano } from '@/features/administracao/FormularioPlano'
import { usePerfil } from '@/features/conta/usePerfil'
import { PaginaNaoEncontrada } from '@/layout/PaginaNaoEncontrada'
import { api, type Esquemas, exigir } from '@/lib/api'
import { formatarData, formatarMegabytes, formatarMoeda, hojeIso } from '@/lib/formatos'

type Espaco = Esquemas['EspacoAdministrado']
type Plano = Esquemas['PlanoResumo']

export function PaginaAdministracao() {
  const { data: perfil } = usePerfil()
  const { data: planos, error, isPending, refetch } = useQuery({
    queryKey: ['admin', 'planos'],
    queryFn: ({ signal }) => exigir(api.GET('/api/admin/planos', { signal })),
    enabled: perfil?.administrador === true,
  })
  if (perfil && !perfil.administrador) return <PaginaNaoEncontrada />
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />

  return (
    <>
      <h1 className="text-2xl font-semibold tracking-tight">Administração</h1>
      <Planos planos={planos} />
      <Espacos planos={planos} />
    </>
  )
}

function Planos({ planos }: { planos: Plano[] }) {
  const [plano, setPlano] = useState<Plano>()
  return (
    <section className="flex flex-col gap-3">
      <h2 className="text-lg font-medium">Planos</h2>
      {!planos.some(({ padrao }) => padrao) && (
        <p className="text-sm text-muted-foreground">
          Nenhum plano está marcado como padrão, então espaços sem assinatura não têm limites.
        </p>
      )}
      <ul className="divide-y rounded-xl border">
        {planos.map((item) => (
          <li key={item.id} className="flex items-center justify-between gap-2 p-3 pl-4">
            <div className="min-w-0">
              <p className="font-medium">
                {item.nome} {item.padrao && <Badge variant="secondary">Padrão</Badge>}
              </p>
              <p className="text-sm text-muted-foreground">
                {formatarMoeda(item.precoCentavos)} · {item.lancamentosMes} lançamentos por mês · {item.anexosMb} MB ·{' '}
                {item.usuariosExtras} pessoas · {item.moedasExtras} moedas
              </p>
            </div>
            <Button variant="outline" size="sm" aria-label={`Editar ${item.nome}`} onClick={() => setPlano(item)}>
              Editar
            </Button>
          </li>
        ))}
      </ul>
      <JanelaEdicao
        aberta={plano !== undefined}
        aoMudar={() => setPlano(undefined)}
        titulo="Editar plano"
        descricao="Os novos limites valem na hora para quem usa este plano. Nada do que já existe é apagado."
      >
        {plano && <FormularioPlano plano={plano} aoSalvar={() => setPlano(undefined)} />}
      </JanelaEdicao>
    </section>
  )
}

function Espacos({ planos }: { planos: Plano[] }) {
  const [busca, setBusca] = useState('')
  const termo = useDeferredValue(busca.trim())
  const [espaco, setEspaco] = useState<Espaco>()
  const { data, error, isPending, refetch, hasNextPage, fetchNextPage, isFetchingNextPage } = useInfiniteQuery({
    queryKey: ['admin', 'espacos', termo],
    queryFn: ({ pageParam, signal }) =>
      exigir(api.GET('/api/admin/espacos', { signal, params: { query: { Busca: termo || undefined, Cursor: pageParam } } })),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (pagina) => pagina.proximo ?? undefined,
  })
  const espacos = data?.pages.flatMap((pagina) => pagina.itens) ?? []

  return (
    <section className="flex flex-col gap-3">
      <h2 className="text-lg font-medium">Espaços</h2>
      <Input
        type="search"
        aria-label="Buscar espaço"
        placeholder="Nome do espaço ou e-mail de um membro"
        value={busca}
        maxLength={100}
        onChange={({ target }) => setBusca(target.value)}
      />
      {isPending && <Carregando />}
      {error && <Falha erro={error} aoTentar={() => void refetch()} />}
      {data && espacos.length === 0 && <Vazio titulo="Nenhum espaço" descricao="Nenhum espaço corresponde à busca." />}
      {espacos.length > 0 && (
        <ul className="divide-y rounded-xl border">
          {espacos.map((item) => (
            <li key={item.id} className="flex items-center justify-between gap-2 p-3 pl-4">
              <div className="min-w-0">
                <p className="truncate font-medium">{item.nome}</p>
                <p className="text-sm text-muted-foreground">
                  {item.membros} membros · {item.lancamentos} lançamentos · {formatarMegabytes(item.anexosBytes)}
                </p>
                <Situacao espaco={item} plano={planos.find(({ id }) => id === item.planoId)} />
              </div>
              <Button variant="outline" size="sm" aria-label={`Plano de ${item.nome}`} onClick={() => setEspaco(item)}>
                Plano
              </Button>
            </li>
          ))}
        </ul>
      )}
      {hasNextPage && (
        <Button variant="outline" disabled={isFetchingNextPage} onClick={() => void fetchNextPage()}>
          Carregar mais
        </Button>
      )}
      <JanelaEdicao
        aberta={espaco !== undefined}
        aoMudar={() => setEspaco(undefined)}
        titulo="Assinatura do espaço"
        descricao="Depois do vencimento, o espaço fica somente para leitura e exportação."
      >
        {espaco && <FormularioAssinatura espaco={espaco} planos={planos} aoSalvar={() => setEspaco(undefined)} />}
      </JanelaEdicao>
    </section>
  )
}

function Situacao({ espaco: { venceEm }, plano }: { espaco: Espaco; plano?: Plano }) {
  if (!plano) return <Badge variant="outline">Sem assinatura</Badge>
  const vencida = venceEm !== null && venceEm < hojeIso()
  return (
    <Badge variant={vencida ? 'destructive' : 'secondary'}>
      {plano.nome}
      {venceEm && ` · ${vencida ? 'venceu em' : 'até'} ${formatarData(venceEm)}`}
    </Badge>
  )
}
