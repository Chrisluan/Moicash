import { useQuery } from '@tanstack/react-query'
import { EllipsisVerticalIcon, PlusIcon } from 'lucide-react'
import { lazy, Suspense, useState } from 'react'
import { toast } from 'sonner'
import { Dinheiro } from '@/componentes/Dinheiro'
import { Button } from '@/components/ui/button'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Skeleton } from '@/components/ui/skeleton'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { Seletor } from '@/componentes/Seletor'
import { useFiltros } from '@/componentes/useFiltros'
import { type Resumo, useCadastro, useExcluir } from '@/features/cadastros/recursos'
import { usePodeEditar } from '@/features/conta/useAcesso'
import { FormularioCenario } from '@/features/negocio/FormularioCenario'
import { CartaoNumeros } from '@/features/relatorios/Numeros'
import { TabelaRelatorio } from '@/features/relatorios/TabelaRelatorio'
import { api, exigir, mensagemDe } from '@/lib/api'
import { formatarMesCurto } from '@/lib/formatos'

type Cenario = Resumo<'cenarios'>

const Grafico = lazy(() => import('@/features/relatorios/Grafico'))

export function VisaoCenarios() {
  const { ler, mudar } = useFiltros()
  const [janela, setJanela] = useState<{ cenario?: Cenario }>()
  const podeEditar = usePodeEditar('metas')
  const { data, error, isPending, refetch } = useCadastro('cenarios')
  const { mutate: excluir } = useExcluir('cenarios', () => toast.success('Cenário excluído'))
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const atual = data.find(({ id }) => id === ler('cenario')) ?? data[0]
  const fechar = () => setJanela(undefined)

  return (
    <>
      <div className="flex flex-wrap items-center gap-2">
        {atual && (
          <>
            <div className="w-full sm:w-64">
              <Seletor
                rotulo="Cenário"
                valor={atual.id}
                aoMudar={(id) => mudar('cenario', id)}
                opcoes={data.map(({ id, nome }) => ({ valor: id, rotulo: nome }))}
              />
            </div>
            {podeEditar && (
              <DropdownMenu>
                <DropdownMenuTrigger asChild>
                  <Button variant="ghost" size="icon" aria-label={`Ações de ${atual.nome}`}>
                    <EllipsisVerticalIcon />
                  </Button>
                </DropdownMenuTrigger>
                <DropdownMenuContent align="end">
                  <DropdownMenuItem onSelect={() => setJanela({ cenario: atual })}>Editar</DropdownMenuItem>
                  <DropdownMenuItem variant="destructive" onSelect={() => excluir(atual, { onError: (erro) => toast.error(mensagemDe(erro)) })}>
                    Excluir
                  </DropdownMenuItem>
                </DropdownMenuContent>
              </DropdownMenu>
            )}
          </>
        )}
        {podeEditar && (
          <Button variant="outline" onClick={() => setJanela({})}>
            <PlusIcon />
            Adicionar cenário
          </Button>
        )}
      </div>
      {atual ? (
        <Projecao cenario={atual} />
      ) : (
        <Vazio titulo="Nenhum cenário" descricao="Simule os próximos 12 meses mudando receitas e despesas sem mexer nos lançamentos." />
      )}
      <JanelaEdicao
        aberta={janela !== undefined}
        aoMudar={fechar}
        titulo={janela?.cenario ? 'Editar cenário' : 'Adicionar cenário'}
        descricao="A projeção parte da média dos últimos meses confirmados."
      >
        <FormularioCenario atual={janela?.cenario} aoSalvar={fechar} />
      </JanelaEdicao>
    </>
  )
}

function Projecao({ cenario }: { cenario: Cenario }) {
  const { data, error, isPending, refetch } = useQuery({
    queryKey: ['relatorio', 'cenario', cenario.id, cenario.rev],
    queryFn: ({ signal }) => exigir(api.GET('/api/cenarios/{id}/projecao', { signal, params: { path: { id: cenario.id } } })),
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const { meses } = data

  return (
    <>
      <CartaoNumeros
        numeros={[
          { rotulo: 'Saldo hoje', valor: <Dinheiro centavos={data.saldoInicialCentavos} /> },
          { rotulo: 'Receita média por mês', valor: <Dinheiro centavos={data.receitaMediaCentavos} /> },
          { rotulo: 'Despesa média por mês', valor: <Dinheiro centavos={data.despesaMediaCentavos} /> },
          { rotulo: 'Saldo em 12 meses', valor: <Dinheiro centavos={meses[meses.length - 1].saldoCentavos} /> },
        ]}
      />
      <Suspense fallback={<Skeleton className="h-64" />}>
        <Grafico
          tipo="linha"
          descricao={`Saldo projetado no cenário ${cenario.nome}`}
          moeda="BRL"
          series={[
            { chave: 'cenario', rotulo: 'Com o cenário', cor: 'var(--chart-1)' },
            { chave: 'atual', rotulo: 'Sem mudanças', cor: 'var(--chart-2)' },
          ]}
          dados={meses.map(({ mes, saldoCentavos, saldoSemMudancasCentavos }) => ({ mes, cenario: saldoCentavos, atual: saldoSemMudancasCentavos }))}
        />
      </Suspense>
      <TabelaRelatorio
        colunas={['Mês', 'Receitas', 'Despesas', 'Saldo', 'Saldo sem mudanças']}
        linhas={meses.map((mes) => ({
          id: mes.mes,
          titulo: formatarMesCurto(mes.mes),
          valores: [mes.receitasCentavos, mes.despesasCentavos, mes.saldoCentavos, mes.saldoSemMudancasCentavos].map((valor, coluna) => <Dinheiro key={coluna} centavos={valor} />),
        }))}
      />
    </>
  )
}
