import { EllipsisVerticalIcon, PlusIcon } from 'lucide-react'
import { useState } from 'react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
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
import { usePodeEditar } from '@/features/conta/useAcesso'
import { Andamento } from '@/features/metas/Andamento'
import { FormularioMeta } from '@/features/metas/FormularioMeta'
import { rotulosTipoMeta } from '@/features/metas/tipos'
import { useAcompanhamento } from '@/features/relatorios/useRelatorios'
import { mensagemDe } from '@/lib/api'
import { formatarMesCurto, formatarMoeda, limitesDoMes } from '@/lib/formatos'

type Meta = Resumo<'metas'>

export function PaginaMetas() {
  const { mes, mudar } = useFiltros()
  const [janela, setJanela] = useState<{ meta?: Meta }>()
  const podeEditar = usePodeEditar('metas')
  const fechar = () => setJanela(undefined)

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold tracking-tight">Metas</h1>
        <div className="flex flex-wrap items-center gap-2">
          <NavegadorMes mes={mes} aoMudar={(novo) => mudar('mes', novo)} />
          {podeEditar && (
            <Button variant="outline" onClick={() => setJanela({})}>
              <PlusIcon />
              Adicionar meta
            </Button>
          )}
        </div>
      </div>
      <Lista mes={mes} podeEditar={podeEditar} aoEditar={(meta) => setJanela({ meta })} />
      <JanelaEdicao
        aberta={janela !== undefined}
        aoMudar={fechar}
        titulo={janela?.meta ? 'Editar meta' : 'Adicionar meta'}
        descricao="Defina um limite de gasto ou um valor a alcançar."
      >
        <FormularioMeta atual={janela?.meta} aoSalvar={fechar} />
      </JanelaEdicao>
    </>
  )
}

type PropriedadesLista = { mes: string; podeEditar: boolean; aoEditar: (meta: Meta) => void }

function Lista({ mes, podeEditar, aoEditar }: PropriedadesLista) {
  const { de, ate } = limitesDoMes(mes)
  const { data: metas, error: erroMetas, refetch: lerMetas } = useCadastro('metas')
  const { data: andamentos, error: erroAndamento, refetch: lerAndamento } = useAcompanhamento(de, ate)
  const erro = erroMetas ?? erroAndamento
  if (erro) return <Falha erro={erro} aoTentar={() => void Promise.all([lerMetas(), lerAndamento()])} />
  if (!metas || !andamentos) return <Carregando />
  if (metas.length === 0) return <Vazio titulo="Nenhuma meta" descricao="Crie uma meta para acompanhar gastos, economia ou investimentos." />

  const ativas = new Map(andamentos.map((andamento) => [andamento.id, andamento]))
  return (
    <ul className="divide-y rounded-xl border">
      {metas
        .toSorted((a, b) => Number(ativas.has(b.id)) - Number(ativas.has(a.id)))
        .map((meta) => {
          const andamento = ativas.get(meta.id)
          return (
            <li key={meta.id} className="flex items-center gap-2 p-3 pl-4">
              {andamento ? <Andamento meta={andamento} /> : <ForaDoMes meta={meta} />}
              {podeEditar && <Acoes meta={meta} aoEditar={() => aoEditar(meta)} />}
            </li>
          )
        })}
    </ul>
  )
}

function ForaDoMes({ meta }: { meta: Meta }) {
  const periodo = `${formatarMesCurto(meta.inicio)}${meta.fim ? ` a ${formatarMesCurto(meta.fim)}` : ' em diante'}`
  return (
    <div className="min-w-0 flex-1">
      <p className="truncate font-medium">{meta.nome}</p>
      <p className="text-sm text-muted-foreground">
        {[rotulosTipoMeta[meta.tipo], formatarMoeda(meta.valorCentavos, meta.moeda), meta.arquivada ? 'Arquivada' : periodo].join(' · ')}
      </p>
    </div>
  )
}

function Acoes({ meta, aoEditar }: { meta: Meta; aoEditar: () => void }) {
  const { mutate: excluir } = useExcluir('metas', () => toast.success('Meta excluída'))
  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button variant="ghost" size="icon" aria-label={`Ações de ${meta.nome}`}>
          <EllipsisVerticalIcon />
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end">
        <DropdownMenuItem onSelect={aoEditar}>Editar</DropdownMenuItem>
        <DropdownMenuItem
          variant="destructive"
          onSelect={() => excluir(meta, { onError: (erro) => toast.error(mensagemDe(erro)) })}
        >
          Excluir
        </DropdownMenuItem>
      </DropdownMenuContent>
    </DropdownMenu>
  )
}
