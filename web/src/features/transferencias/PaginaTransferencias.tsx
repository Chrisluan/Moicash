import { EllipsisVerticalIcon, PlusIcon } from 'lucide-react'
import { useState } from 'react'
import { toast } from 'sonner'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { Dinheiro } from '@/componentes/Dinheiro'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { NavegadorMes } from '@/componentes/NavegadorMes'
import { useFiltros } from '@/componentes/useFiltros'
import { type Resumo, useCadastro, useExcluir } from '@/features/cadastros/recursos'
import { usePodeEditar } from '@/features/conta/useAcesso'
import { AndamentoTransferencia } from '@/features/transferencias/AndamentoTransferencia'
import { FormularioTransferencia } from '@/features/transferencias/FormularioTransferencia'
import { useAcompanhamentoTransferencias } from '@/features/transferencias/useAcompanhamentoTransferencias'
import { mensagemDe } from '@/lib/api'
import { formatarData, formatarMoeda, formatarPercentual, limitesDoMes } from '@/lib/formatos'

type Regra = Resumo<'transferencias'>

export function PaginaTransferencias() {
  const { mes, mudar } = useFiltros()
  const [janela, setJanela] = useState<{ regra?: Regra }>()
  const podeEditar = usePodeEditar('cadastros')
  const fechar = () => setJanela(undefined)

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold tracking-tight">Transferências programadas</h1>
        <div className="flex flex-wrap items-center gap-2">
          <NavegadorMes mes={mes} aoMudar={(novo) => mudar('mes', novo)} />
          {podeEditar && (
            <Button variant="outline" onClick={() => setJanela({})}>
              <PlusIcon />
              Programar transferência
            </Button>
          )}
        </div>
      </div>
      <Lista mes={mes} podeEditar={podeEditar} aoEditar={(regra) => setJanela({ regra })} />
      <JanelaEdicao
        aberta={janela !== undefined}
        aoMudar={fechar}
        titulo={janela?.regra ? 'Editar transferência programada' : 'Programar transferência'}
        descricao="A cada nova entrada na conta de origem, o sistema pergunta se é para transferir."
      >
        <FormularioTransferencia atual={janela?.regra} aoSalvar={fechar} />
      </JanelaEdicao>
    </>
  )
}

type PropriedadesLista = { mes: string; podeEditar: boolean; aoEditar: (regra: Regra) => void }

function Lista({ mes, podeEditar, aoEditar }: PropriedadesLista) {
  const { de, ate } = limitesDoMes(mes)
  const { data: contas } = useCadastro('contas')
  const { data: regras, error: erroRegras, refetch: lerRegras } = useCadastro('transferencias')
  const { data: andamentos, error: erroAndamento, refetch: lerAndamento } = useAcompanhamentoTransferencias(de, ate)
  const erro = erroRegras ?? erroAndamento
  if (erro) return <Falha erro={erro} aoTentar={() => void Promise.all([lerRegras(), lerAndamento()])} />
  if (!regras || !andamentos) return <Carregando />
  if (regras.length === 0) {
    return <Vazio titulo="Nenhuma transferência programada" descricao="Programe, por exemplo, 10% de tudo que entra para outra conta." />
  }

  const totais = new Map<string, number>()
  for (const { moeda, acumuladoCentavos } of andamentos) totais.set(moeda, (totais.get(moeda) ?? 0) + acumuladoCentavos)

  return (
    <>
      {[...totais].map(([moeda, total]) => (
        <div key={moeda} className="rounded-xl border p-4">
          <p className="text-sm text-muted-foreground">Total guardado até {formatarData(ate)}</p>
          <p className="text-2xl font-semibold tabular-nums">
            <Dinheiro centavos={total} moeda={moeda} />
          </p>
        </div>
      ))}
      <ul className="divide-y rounded-xl border">
        {regras.map((regra) => {
          const moeda = contas?.find(({ id }) => id === regra.contaOrigemId)?.moeda ?? 'BRL'
          const andamento = andamentos.find(({ regraId }) => regraId === regra.id)
          const zerado = { ...regra, regraId: regra.id, moeda, confirmadoCentavos: 0, agendadoCentavos: 0, acumuladoCentavos: 0 }
          const quanto = regra.percentualCentesimos
            ? `${formatarPercentual(regra.percentualCentesimos)} de cada entrada`
            : `${formatarMoeda(regra.valorCentavos ?? 0, moeda)} por entrada`
          return (
            <li key={regra.id} className="flex items-center gap-2 p-3 pl-4">
              <AndamentoTransferencia regra={andamento ?? zerado} detalhe={quanto} />
              {regra.arquivada && <Badge variant="outline">Pausada</Badge>}
              {podeEditar && <Acoes regra={regra} aoEditar={() => aoEditar(regra)} />}
            </li>
          )
        })}
      </ul>
    </>
  )
}

function Acoes({ regra, aoEditar }: { regra: Regra; aoEditar: () => void }) {
  const { mutate: excluir } = useExcluir('transferencias', () => toast.success('Transferência programada excluída'))
  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button variant="ghost" size="icon" aria-label={`Ações de ${regra.nome}`}>
          <EllipsisVerticalIcon />
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end">
        <DropdownMenuItem onSelect={aoEditar}>Editar</DropdownMenuItem>
        <DropdownMenuItem
          variant="destructive"
          onSelect={() => excluir(regra, { onError: (erro) => toast.error(mensagemDe(erro)) })}
        >
          Excluir
        </DropdownMenuItem>
      </DropdownMenuContent>
    </DropdownMenu>
  )
}
