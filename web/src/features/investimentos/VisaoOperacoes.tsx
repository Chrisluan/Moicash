import { useInfiniteQuery, useMutation } from '@tanstack/react-query'
import { EllipsisVerticalIcon, PlusIcon, UploadIcon } from 'lucide-react'
import { useState } from 'react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { Exportar } from '@/componentes/Exportar'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { Seletor } from '@/componentes/Seletor'
import { useFiltros } from '@/componentes/useFiltros'
import { type Resumo, useCadastro, useInvalidarFinancas } from '@/features/cadastros/recursos'
import { usePodeEditar } from '@/features/conta/useAcesso'
import { formatarNumero, provento, rotulosTipo } from '@/features/investimentos/classes'
import { FormularioOperacao } from '@/features/investimentos/FormularioOperacao'
import { ImportarNota } from '@/features/investimentos/ImportarNota'
import { api, type Esquemas, exigir, mensagemDe } from '@/lib/api'
import { formatarData, formatarMoeda } from '@/lib/formatos'

type Operacao = Esquemas['OperacaoResumo']

export function VisaoOperacoes() {
  const { ler, mudar } = useFiltros()
  const [janela, setJanela] = useState<{ operacao?: Operacao }>()
  const [importando, setImportando] = useState(false)
  const podeEditar = usePodeEditar('investimentos')
  const { data: ativos, error, isPending, refetch } = useCadastro('ativos')
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  if (importando) return <ImportarNota ativos={ativos} aoFechar={() => setImportando(false)} />
  const fechar = () => setJanela(undefined)

  return (
    <>
      <div className="flex flex-wrap items-center gap-2 print:hidden">
        <div className="w-full sm:w-64">
          <Seletor
            rotulo="Investimento"
            valor={ler('ativo')}
            aoMudar={(id) => mudar('ativo', id)}
            opcoes={ativos.map(({ id, nome, codigo }) => ({ valor: id, rotulo: codigo ?? nome }))}
            vazio="Todos os investimentos"
          />
        </div>
        {podeEditar && (
          <>
            <Button variant="outline" disabled={ativos.length === 0} onClick={() => setJanela({})}>
              <PlusIcon />
              Nova operação
            </Button>
            <Button variant="outline" onClick={() => setImportando(true)}>
              <UploadIcon />
              Importar nota
            </Button>
          </>
        )}
        <Exportar
          nome="investimentos"
          buscar={(formato) => exigir(api.GET('/api/operacoes/exportar', { params: { query: { formato } }, parseAs: 'blob' }))}
        />
      </div>
      <Lista ativos={ativos} ativoId={ler('ativo')} aoEditar={podeEditar ? (operacao) => setJanela({ operacao }) : undefined} />
      <JanelaEdicao
        aberta={janela !== undefined}
        aoMudar={fechar}
        titulo={janela?.operacao ? 'Editar operação' : 'Nova operação'}
        descricao="O preço médio e o imposto são recalculados com a operação."
      >
        <FormularioOperacao atual={janela?.operacao} ativos={ativos} ativoInicial={ler('ativo')} aoSalvar={fechar} />
      </JanelaEdicao>
    </>
  )
}

function Lista({ ativos, ativoId, aoEditar }: { ativos: Resumo<'ativos'>[]; ativoId: string; aoEditar?: (operacao: Operacao) => void }) {
  const invalidar = useInvalidarFinancas()
  const { data, error, isPending, refetch, hasNextPage, fetchNextPage, isFetchingNextPage } = useInfiniteQuery({
    queryKey: ['relatorio', 'operacoes', ativoId],
    queryFn: ({ pageParam, signal }) =>
      exigir(api.GET('/api/operacoes', { signal, params: { query: { AtivoId: ativoId || undefined, Cursor: pageParam } } })),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (pagina) => pagina.proximo ?? undefined,
  })
  const { mutate: excluir } = useMutation({
    mutationFn: ({ id, rev }: Operacao) =>
      exigir(api.DELETE('/api/operacoes/{id}', { params: { path: { id }, header: { 'If-Match': `"${rev}"` } } })),
    onSuccess: async () => {
      toast.success('Operação excluída')
      await invalidar()
    },
    onError: (erro) => toast.error(mensagemDe(erro)),
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const operacoes = data.pages.flatMap((pagina) => pagina.itens)
  if (operacoes.length === 0) {
    return <Vazio titulo="Nenhuma operação" descricao="Registre compras, vendas e proventos, ou importe a nota da corretora." />
  }

  return (
    <>
      <ul className="divide-y rounded-xl border">
        {operacoes.map((operacao) => {
          const ativo = ativos.find(({ id }) => id === operacao.ativoId)
          const nome = ativo?.codigo ?? ativo?.nome ?? 'Investimento'
          return (
            <li key={operacao.id} className="flex items-center gap-2 p-3">
              <div className="min-w-0 flex-1">
                <p className="truncate font-medium">
                  {rotulosTipo[operacao.tipo]} · {nome}
                </p>
                <p className="truncate text-sm text-muted-foreground">
                  {[
                    formatarData(operacao.data),
                    !provento(operacao.tipo) && (operacao.tipo === 'desdobramento' ? `1 vira ${formatarNumero(operacao.quantidade)}` : formatarNumero(operacao.quantidade)),
                    operacao.instituicao,
                  ]
                    .filter(Boolean)
                    .join(' · ')}
                </p>
              </div>
              {operacao.valorCentavos > 0 && <span className="font-medium tabular-nums">{formatarMoeda(operacao.valorCentavos, ativo?.moeda)}</span>}
              {aoEditar && (
                <DropdownMenu>
                  <DropdownMenuTrigger asChild>
                    <Button variant="ghost" size="icon" aria-label={`Ações de ${rotulosTipo[operacao.tipo]} de ${nome}`}>
                      <EllipsisVerticalIcon />
                    </Button>
                  </DropdownMenuTrigger>
                  <DropdownMenuContent align="end">
                    <DropdownMenuItem onSelect={() => aoEditar(operacao)}>Editar</DropdownMenuItem>
                    <DropdownMenuItem variant="destructive" onSelect={() => excluir(operacao)}>
                      Excluir
                    </DropdownMenuItem>
                  </DropdownMenuContent>
                </DropdownMenu>
              )}
            </li>
          )
        })}
      </ul>
      {hasNextPage && (
        <Button variant="outline" disabled={isFetchingNextPage} onClick={() => void fetchNextPage()}>
          Carregar mais
        </Button>
      )}
    </>
  )
}
