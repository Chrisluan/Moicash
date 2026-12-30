import { EllipsisVerticalIcon, PlusIcon } from 'lucide-react'
import { useState, type ReactNode } from 'react'
import { Link } from 'react-router'
import { toast } from 'sonner'
import { Dinheiro } from '@/componentes/Dinheiro'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { NavegadorMes } from '@/componentes/NavegadorMes'
import { useFiltros } from '@/componentes/useFiltros'
import { type Resumo, useCadastro, useExcluir } from '@/features/cadastros/recursos'
import { Cotacoes } from '@/features/cambios/Cotacoes'
import { usePodeEditar } from '@/features/conta/useAcesso'
import { FormularioConta } from '@/features/contas/FormularioConta'
import { opcoesTipoConta } from '@/features/contas/tipos'
import { useSaldos } from '@/features/contas/useSaldos'
import { FechamentoCaixa } from '@/features/fechamento/FechamentoCaixa'
import { mensagemDe } from '@/lib/api'
import { deslocarMes, formatarComSinal, formatarData, formatarMoeda, hojeIso, limitesDoMes, corDoValor } from '@/lib/formatos'

type Janela = { conta?: Resumo<'contas'> }

export function PaginaContas() {
  const [janela, setJanela] = useState<Janela>()
  const podeEditar = usePodeEditar('cadastros')
  const { mes, mudar } = useFiltros()
  const fechar = () => setJanela(undefined)

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold tracking-tight">Contas</h1>
        <div className="flex flex-wrap items-center gap-2">
          <NavegadorMes mes={mes} aoMudar={(novo) => mudar('mes', novo)} />
          {podeEditar && (
            <Button variant="outline" onClick={() => setJanela({})}>
              <PlusIcon />
              Adicionar conta
            </Button>
          )}
        </div>
      </div>
      <Totais mes={mes} />
      <FechamentoCaixa />
      <Lista mes={mes} podeEditar={podeEditar} aoEditar={(conta) => setJanela({ conta })} />
      <JanelaEdicao
        aberta={janela !== undefined}
        aoMudar={fechar}
        titulo={janela?.conta ? 'Editar conta' : 'Adicionar conta'}
        descricao="O saldo inicial é o valor que já existia antes do primeiro lançamento."
      >
        <FormularioConta atual={janela?.conta} aoSalvar={fechar} />
      </JanelaEdicao>
    </>
  )
}

/** Saldos no fim do mês escolhido e no fim do anterior, para mostrar o resultado do mês. */
function useSaldosDoMes(mes: string) {
  const { data } = useSaldos(limitesDoMes(mes).ate)
  const { data: anterior } = useSaldos(limitesDoMes(deslocarMes(mes, -1)).ate)
  const encerrado = mes < hojeIso().slice(0, 7)
  return { data, anterior, encerrado }
}

function Totais({ mes }: { mes: string }) {
  const { data, anterior, encerrado } = useSaldosDoMes(mes)
  const { data: contas } = useCadastro('contas')
  if (!data?.totais.length) return null
  const { consolidado } = data
  const estrangeiras = data.totais.map(({ moeda }) => moeda).filter((moeda) => moeda !== 'BRL')
  const somaCartao = contas?.some(({ tipo, incluirNoTotal }) => tipo === 'cartao' && incluirNoTotal)
  return (
    <div className="grid gap-4 sm:grid-cols-2">
      {data.totais.map(({ moeda, confirmadoCentavos, projetadoCentavos }) => {
        const inicio = anterior?.totais.find((total) => total.moeda === moeda)?.projetadoCentavos
        return (
          <Card key={moeda}>
            <CardContent className="grid grid-cols-2 gap-4">
              <Numero rotulo="Saldo confirmado hoje" valor={<Dinheiro centavos={confirmadoCentavos} moeda={moeda} />} />
              <Numero
                rotulo={encerrado ? `Saldo em ${formatarData(data.ate)}` : `Projetado até ${formatarData(data.ate)}`}
                valor={<Dinheiro centavos={projetadoCentavos} moeda={moeda} />}
              />
              {inicio !== undefined && (
                <Numero
                  rotulo={encerrado ? 'Resultado do mês' : 'Resultado previsto do mês'}
                  valor={<Dinheiro centavos={projetadoCentavos - inicio} moeda={moeda} comSinal />}
                />
              )}
            </CardContent>
          </Card>
        )
      })}
      {consolidado && (
        <Card className="sm:col-span-2">
          <CardContent className="flex flex-wrap items-center justify-between gap-4">
            <div className="grid min-w-full flex-1 grid-cols-2 gap-4 sm:min-w-0">
              <Numero rotulo="Tudo em reais" valor={<Dinheiro centavos={consolidado.confirmadoCentavos} />} />
              <Numero rotulo="Projetado em reais" valor={<Dinheiro centavos={consolidado.projetadoCentavos} />} />
            </div>
            <Cotacoes moedas={estrangeiras} />
            {consolidado.semCotacao.length > 0 && (
              <p className="w-full text-sm text-muted-foreground">
                Sem cotação, fora desta soma: {consolidado.semCotacao.join(', ')}
              </p>
            )}
          </CardContent>
        </Card>
      )}
      {somaCartao && <p className="text-sm text-muted-foreground sm:col-span-2">O total já desconta o que se deve nos cartões.</p>}
    </div>
  )
}

function Numero({ rotulo, valor }: { rotulo: string; valor: ReactNode }) {
  return (
    <div className="min-w-0">
      <p className="text-sm text-muted-foreground">{rotulo}</p>
      <p className="text-lg font-semibold tabular-nums">{valor}</p>
    </div>
  )
}

type PropriedadesLista = { mes: string; podeEditar: boolean; aoEditar: (conta: Resumo<'contas'>) => void }

function Lista({ mes, podeEditar, aoEditar }: PropriedadesLista) {
  const { data, error, isPending, refetch } = useCadastro('contas')
  const { data: saldos, anterior, encerrado } = useSaldosDoMes(mes)
  const { mutate: excluir } = useExcluir('contas', () => toast.success('Conta excluída'))
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const contas = data.filter(({ tipo }) => tipo !== 'cartao')
  if (contas.length === 0) return <Vazio titulo="Nenhuma conta" descricao="Cadastre sua primeira conta para começar a lançar." />

  const porConta = new Map(saldos?.contas.map((saldo) => [saldo.contaId, saldo]))
  const noInicio = new Map(anterior?.contas.map((saldo) => [saldo.contaId, saldo.projetadoCentavos]))
  return (
    <ul className="divide-y rounded-xl border">
      {contas.map((conta) => {
        const saldo = porConta.get(conta.id)
        const inicio = noInicio.get(conta.id)
        return (
          <li key={conta.id} className="flex items-center gap-2 p-3 pl-4">
            <Link to={`/contas/${conta.id}?mes=${mes}`} className="flex min-w-0 flex-1 flex-wrap items-center justify-between gap-x-4 gap-y-1">
              <div className="min-w-0">
                <p className="truncate font-medium">{conta.nome}</p>
                <p className="text-sm text-muted-foreground">
                  {opcoesTipoConta.find(({ valor }) => valor === conta.tipo)?.rotulo}
                </p>
              </div>
              {saldo && (
                <div className="tabular-nums sm:text-right">
                  <p className="font-medium">
                    <Dinheiro centavos={saldo.confirmadoCentavos} moeda={conta.moeda} />
                  </p>
                  <p className={`text-sm ${corDoValor(saldo.projetadoCentavos) || 'text-muted-foreground'}`}>
                    {formatarMoeda(saldo.projetadoCentavos, conta.moeda)} {encerrado ? 'no fim do mês' : 'projetado'}
                  </p>
                  {inicio !== undefined && (
                    <p className={`text-sm ${corDoValor(saldo.projetadoCentavos - inicio) || 'text-muted-foreground'}`}>
                      {formatarComSinal(saldo.projetadoCentavos - inicio, conta.moeda)} no mês
                    </p>
                  )}
                </div>
              )}
            </Link>
            {conta.arquivada && <Badge variant="outline">Arquivada</Badge>}
            {podeEditar && (
              <DropdownMenu>
                <DropdownMenuTrigger asChild>
                  <Button variant="ghost" size="icon" aria-label={`Ações de ${conta.nome}`}>
                    <EllipsisVerticalIcon />
                  </Button>
                </DropdownMenuTrigger>
                <DropdownMenuContent align="end">
                  <DropdownMenuItem onSelect={() => aoEditar(conta)}>Editar</DropdownMenuItem>
                  <DropdownMenuItem
                    variant="destructive"
                    onSelect={() => excluir(conta, { onError: (erro) => toast.error(mensagemDe(erro)) })}
                  >
                    Excluir
                  </DropdownMenuItem>
                </DropdownMenuContent>
              </DropdownMenu>
            )}
          </li>
        )
      })}
    </ul>
  )
}
