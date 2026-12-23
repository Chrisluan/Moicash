import { useDeferredValue, useState } from 'react'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { NavegadorMes } from '@/componentes/NavegadorMes'
import { Seletor } from '@/componentes/Seletor'
import { useFiltros } from '@/componentes/useFiltros'
import { nomeCompleto, opcoesCategoria, opcoesDe } from '@/features/cadastros/opcoes'
import { useCadastro } from '@/features/cadastros/recursos'
import { usePodeEditar } from '@/features/conta/useAcesso'
import type { Abrir } from '@/features/lancamentos/AcoesLancamento'
import { BarraLote } from '@/features/lancamentos/BarraLote'
import { ExcluirLancamento } from '@/features/lancamentos/ExcluirLancamento'
import { JanelaLancamento } from '@/features/lancamentos/JanelaLancamento'
import { opcoesStatus, opcoesTipo } from '@/features/lancamentos/rotulos'
import { type Nomes, type Selecao, TabelaLancamentos } from '@/features/lancamentos/TabelaLancamentos'
import { type Filtros, type Lancamento, useLancamentos } from '@/features/lancamentos/useLancamentos'
import { limitesDoMes } from '@/lib/formatos'

export function PaginaLancamentos() {
  const { mes, ler, mudar } = useFiltros()
  const { data: contas } = useCadastro('contas')
  const { data: categorias } = useCadastro('categorias')
  const busca = useDeferredValue(ler('busca'))
  const { de, ate } = limitesDoMes(mes)
  const filtros: Filtros = {
    De: de,
    Ate: ate,
    ContaId: ler('conta') || undefined,
    CategoriaId: ler('categoria') || undefined,
    Tipo: ler('tipo') || undefined,
    Status: ler('situacao') || undefined,
    Busca: busca || undefined,
  }
  const porId = new Map(categorias?.map((categoria) => [categoria.id, categoria]))
  const nomes: Nomes = {
    contas: new Map(contas?.map((conta) => [conta.id, conta])),
    categorias: new Map(categorias?.map((categoria) => [categoria.id, nomeCompleto(categoria, porId)])),
  }
  const opcoesDeCategoria = [...opcoesCategoria(categorias, 'despesa'), ...opcoesCategoria(categorias, 'receita')]

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold tracking-tight">Lançamentos</h1>
        <NavegadorMes mes={mes} aoMudar={(novo) => mudar('mes', novo)} />
      </div>
      <div className="grid grid-cols-2 gap-2 lg:grid-cols-5">
        <Input
          type="search"
          aria-label="Buscar na descrição"
          placeholder="Buscar"
          maxLength={100}
          className="col-span-2 lg:col-span-1"
          value={ler('busca')}
          onChange={(evento) => mudar('busca', evento.target.value)}
        />
        <Seletor rotulo="Filtrar conta" valor={ler('conta')} aoMudar={(v) => mudar('conta', v)} opcoes={opcoesDe(contas, [ler('conta')])} vazio="Todas as contas" />
        <Seletor rotulo="Filtrar categoria" valor={ler('categoria')} aoMudar={(v) => mudar('categoria', v)} opcoes={opcoesDeCategoria} vazio="Todas as categorias" />
        <Seletor rotulo="Filtrar tipo" valor={ler('tipo')} aoMudar={(v) => mudar('tipo', v)} opcoes={opcoesTipo} vazio="Todos os tipos" />
        <Seletor rotulo="Filtrar situação" valor={ler('situacao')} aoMudar={(v) => mudar('situacao', v)} opcoes={opcoesStatus} vazio="Todas as situações" />
      </div>
      <Resultado key={JSON.stringify(filtros)} filtros={filtros} nomes={nomes} />
    </>
  )
}

type Janela = { acao: Parameters<Abrir>[0]; lancamento: Lancamento }

function Resultado({ filtros, nomes }: { filtros: Filtros; nomes: Nomes }) {
  const podeEditar = usePodeEditar('lancamentos')
  const [selecao, setSelecao] = useState<Selecao>({})
  const [janela, setJanela] = useState<Janela>()
  const { data, error, isPending, refetch, hasNextPage, fetchNextPage, isFetchingNextPage } = useLancamentos(filtros)
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />

  const lancamentos = data.pages.flatMap((pagina) => pagina.itens)
  const selecionados = lancamentos.filter(({ id }) => selecao[id])
  const fechar = () => setJanela(undefined)

  return (
    <>
      {selecionados.length > 0 && <BarraLote selecionados={selecionados} aoConcluir={() => setSelecao({})} />}
      {lancamentos.length === 0 ? (
        <Vazio titulo="Nenhum lançamento" descricao="Use o botão Novo lançamento ou a tecla N para registrar." />
      ) : (
        <TabelaLancamentos
          lancamentos={lancamentos}
          nomes={nomes}
          podeEditar={podeEditar}
          selecao={selecao}
          aoSelecionar={setSelecao}
          aoAbrir={(acao, lancamento) => setJanela({ acao, lancamento })}
        />
      )}
      {hasNextPage && (
        <Button variant="outline" disabled={isFetchingNextPage} onClick={() => void fetchNextPage()}>
          Carregar mais
        </Button>
      )}
      {janela?.acao === 'excluir' && <ExcluirLancamento lancamento={janela.lancamento} aoFechar={fechar} />}
      <JanelaLancamento
        aberta={janela !== undefined && janela.acao !== 'excluir'}
        aoMudar={fechar}
        lancamento={janela?.lancamento}
        clonar={janela?.acao === 'clonar'}
      />
    </>
  )
}
