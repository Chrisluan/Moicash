import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { JanelaAnexos } from '@/features/anexos/JanelaAnexos'
import { nomeCompleto } from '@/features/cadastros/opcoes'
import { useCadastro } from '@/features/cadastros/recursos'
import { usePodeEditar } from '@/features/conta/useAcesso'
import type { Abrir } from '@/features/lancamentos/AcoesLancamento'
import { BarraLote } from '@/features/lancamentos/BarraLote'
import { ExcluirLancamento } from '@/features/lancamentos/ExcluirLancamento'
import { JanelaLancamento } from '@/features/lancamentos/JanelaLancamento'
import { type Nomes, type Selecao, TabelaLancamentos } from '@/features/lancamentos/TabelaLancamentos'
import { type Filtros, type Lancamento, useLancamentos } from '@/features/lancamentos/useLancamentos'
import { EmitirRecibo } from '@/features/recibos/EmitirRecibo'

function useNomes(): Nomes {
  const { data: contas } = useCadastro('contas')
  const { data: categorias } = useCadastro('categorias')
  const porId = new Map(categorias?.map((categoria) => [categoria.id, categoria]))
  return {
    contas: new Map(contas?.map((conta) => [conta.id, conta])),
    categorias: new Map(categorias?.map((categoria) => [categoria.id, nomeCompleto(categoria, porId)])),
  }
}

type Janela = { acao: Parameters<Abrir>[0]; lancamento: Lancamento }

export function ListaLancamentos({ filtros, vazio }: { filtros: Filtros; vazio: string }) {
  const nomes = useNomes()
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
        <Vazio titulo="Nenhum lançamento" descricao={vazio} />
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
      {janela?.acao === 'recibo' && <EmitirRecibo lancamento={janela.lancamento} aoFechar={fechar} />}
      {janela?.acao === 'anexos' && (
        <JanelaAnexos
          lancamento={lancamentos.find(({ id }) => id === janela.lancamento.id) ?? janela.lancamento}
          podeEditar={podeEditar}
          aoFechar={fechar}
        />
      )}
      <JanelaLancamento
        aberta={janela?.acao === 'editar' || janela?.acao === 'clonar'}
        aoMudar={fechar}
        lancamento={janela?.lancamento}
        clonar={janela?.acao === 'clonar'}
      />
    </>
  )
}
