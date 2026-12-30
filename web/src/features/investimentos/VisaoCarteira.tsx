import { useQuery } from '@tanstack/react-query'
import { PlusIcon } from 'lucide-react'
import { useState } from 'react'
import { Dinheiro } from '@/componentes/Dinheiro'
import { Button } from '@/components/ui/button'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { useCadastro } from '@/features/cadastros/recursos'
import { usePodeEditar } from '@/features/conta/useAcesso'
import { formatarNumero, rotulosClasse } from '@/features/investimentos/classes'
import { FormularioAlvos } from '@/features/investimentos/FormularioAlvos'
import { FormularioAtivo } from '@/features/investimentos/FormularioAtivo'
import { FormularioCotacoes } from '@/features/investimentos/FormularioCotacoes'
import { CartaoNumeros } from '@/features/relatorios/Numeros'
import { TabelaRelatorio } from '@/features/relatorios/TabelaRelatorio'
import { api, type Esquemas, exigir } from '@/lib/api'
import { formatarComSinal, formatarData, formatarMoeda, formatarPercentual } from '@/lib/formatos'

type Janela = { tipo: 'ativo'; id?: string } | { tipo: 'cotacoes' } | { tipo: 'alvos' }

const textos: Record<Janela['tipo'], { titulo: string; descricao: string }> = {
  ativo: { titulo: 'Investimento', descricao: 'Depois de criar, registre as compras em Operações.' },
  cotacoes: { titulo: 'Atualizar cotações', descricao: 'Informe o preço de uma unidade na moeda do investimento. Os que ficarem em branco não mudam.' },
  alvos: { titulo: 'Alocação desejada', descricao: 'Distribua 100% entre as classes para ver quanto falta ou sobra em cada uma.' },
}

export function VisaoCarteira() {
  const [janela, setJanela] = useState<Janela>()
  const podeEditar = usePodeEditar('investimentos')
  const { data: ativos } = useCadastro('ativos')
  const { data, error, isPending, refetch } = useQuery({
    queryKey: ['relatorio', 'carteira'],
    queryFn: ({ signal }) => exigir(api.GET('/api/investimentos/carteira', { signal })),
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const fechar = () => setJanela(undefined)
  const { itens, alocacao } = data
  const editar = (id: string) => (podeEditar ? () => setJanela({ tipo: 'ativo', id }) : undefined)
  const semOperacao = (ativos ?? []).filter(({ id, arquivada }) => !arquivada && !itens.some(({ ativoId }) => ativoId === id))

  return (
    <>
      {podeEditar && (
        <div className="flex flex-wrap gap-2 print:hidden">
          <Button variant="outline" onClick={() => setJanela({ tipo: 'ativo' })}>
            <PlusIcon />
            Adicionar investimento
          </Button>
          {itens.length > 0 && (
            <>
              <Button variant="outline" onClick={() => setJanela({ tipo: 'cotacoes' })}>
                Atualizar cotações
              </Button>
              <Button variant="outline" onClick={() => setJanela({ tipo: 'alvos' })}>
                Definir alocação
              </Button>
            </>
          )}
        </div>
      )}
      {itens.length === 0 ? (
        <Vazio titulo="Nenhuma operação" descricao="Adicione um investimento e registre a primeira compra em Operações." />
      ) : (
        <>
          <CartaoNumeros
            numeros={[
              { rotulo: 'Valor hoje', valor: formatarMoeda(data.valorCentavos) },
              { rotulo: 'Custo', valor: formatarMoeda(data.custoCentavos) },
              { rotulo: 'Ganho a realizar', valor: <Dinheiro centavos={data.resultadoCentavos} comSinal /> },
              { rotulo: 'Ganho nas vendas', valor: <Dinheiro centavos={data.realizadoCentavos} comSinal /> },
              { rotulo: 'Proventos', valor: formatarMoeda(data.proventosCentavos) },
            ]}
          />
          <h2 className="text-lg font-medium">Alocação</h2>
          <TabelaRelatorio
            colunas={['Classe', 'Valor', 'Hoje', 'Desejado', 'Ajuste']}
            linhas={alocacao.map(({ classe, valorCentavos, percentual, alvo, ajusteCentavos }) => ({
              id: classe,
              titulo: rotulosClasse[classe],
              valores: [formatarMoeda(valorCentavos), formatarPercentual(percentual), formatarPercentual(alvo), formatarComSinal(ajusteCentavos)],
            }))}
          />
          <h2 className="text-lg font-medium">Investimentos</h2>
          <TabelaRelatorio
            colunas={['Investimento', 'Quantidade', 'Preço médio', 'Cotação', 'Valor', 'Ganho', 'Proventos']}
            linhas={itens.map((item) => ({
              id: item.ativoId,
              titulo: item.codigo ?? item.nome,
              detalhe: detalhe(item),
              aoAbrir: editar(item.ativoId),
              valores: [
                formatarNumero(item.quantidade),
                `${item.moeda} ${formatarNumero(item.precoMedio)}`,
                item.cotacao ? `${item.moeda} ${formatarNumero(item.cotacao)}` : '—',
                formatarMoeda(item.valorCentavos),
                <Dinheiro key="ganho" centavos={item.resultadoCentavos + item.realizadoCentavos} comSinal />,
                formatarMoeda(item.proventosCentavos),
              ],
            }))}
          />
          <p className="text-sm text-muted-foreground">Sem cotação, o investimento aparece pelo custo. Valores em outra moeda usam a cotação cadastrada em Contas.</p>
        </>
      )}
      {semOperacao.length > 0 && (
        <>
          <h2 className="text-lg font-medium">Ainda sem operações</h2>
          <TabelaRelatorio
            colunas={['Investimento', 'Classe']}
            linhas={semOperacao.map(({ id, nome, codigo, classe }) => ({
              id,
              titulo: codigo ?? nome,
              detalhe: codigo ? nome : undefined,
              aoAbrir: editar(id),
              valores: [rotulosClasse[classe]],
            }))}
          />
        </>
      )}
      {janela && (
        <JanelaEdicao aberta aoMudar={fechar} {...textos[janela.tipo]}>
          {janela.tipo === 'ativo' && <FormularioAtivo atual={ativos?.find(({ id }) => id === janela.id)} aoSalvar={fechar} />}
          {janela.tipo === 'cotacoes' && <FormularioCotacoes itens={itens.filter(({ quantidade }) => quantidade !== '0')} aoSalvar={fechar} />}
          {janela.tipo === 'alvos' && <FormularioAlvos alocacao={alocacao} aoSalvar={fechar} />}
        </JanelaEdicao>
      )}
    </>
  )
}

function detalhe({ codigo, nome, classe, cotacaoData }: Esquemas['ItemCarteira']) {
  return [codigo && nome, rotulosClasse[classe], cotacaoData && `cotação de ${formatarData(cotacaoData)}`].filter(Boolean).join(' · ')
}
