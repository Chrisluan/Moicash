import { EllipsisVerticalIcon, PlusIcon } from 'lucide-react'
import { useState } from 'react'
import { NavLink, useParams } from 'react-router'
import { toast } from 'sonner'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { FieldGroup } from '@/components/ui/field'
import { AvisoErro, Carregando, Falha, Vazio } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { Seletor } from '@/componentes/Seletor'
import { definicoes, type RecursoSimples } from '@/features/cadastros/definicoes'
import { FormularioCadastro } from '@/features/cadastros/FormularioCadastro'
import { nomeCompleto, opcoesDe } from '@/features/cadastros/opcoes'
import { type Resumo, useCadastro, useExcluir, useMesclar } from '@/features/cadastros/recursos'
import { usePodeEditar } from '@/features/conta/useAcesso'
import { PaginaNaoEncontrada } from '@/layout/PaginaNaoEncontrada'
import { mensagemDe } from '@/lib/api'

type Registro = Resumo<RecursoSimples>
type Janela = { acao: 'editar' | 'mesclar'; registro?: Registro }

const recursos = Object.keys(definicoes) as RecursoSimples[]

export function PaginaCadastros() {
  const parametros = useParams()
  const recurso = recursos.find((nome) => nome === parametros.recurso)
  if (!recurso) return <PaginaNaoEncontrada />
  return <Conteudo key={recurso} recurso={recurso} />
}

function Conteudo({ recurso }: { recurso: RecursoSimples }) {
  const { titulo, singular } = definicoes[recurso]
  const [janela, setJanela] = useState<Janela>()
  const podeEditar = usePodeEditar('cadastros')
  const fechar = () => setJanela(undefined)

  return (
    <>
      <nav aria-label="Cadastros" className="flex flex-wrap gap-1">
        {recursos.map((nome) => (
          <Button key={nome} variant={nome === recurso ? 'secondary' : 'ghost'} size="sm" asChild>
            <NavLink to={`/cadastros/${nome}`}>{definicoes[nome].titulo}</NavLink>
          </Button>
        ))}
      </nav>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold tracking-tight">{titulo}</h1>
        {podeEditar && (
          <Button variant="outline" onClick={() => setJanela({ acao: 'editar' })}>
            <PlusIcon />
            Adicionar {singular}
          </Button>
        )}
      </div>
      <Lista recurso={recurso} podeEditar={podeEditar} aoAbrir={setJanela} />
      <JanelaEdicao
        aberta={janela?.acao === 'editar'}
        aoMudar={fechar}
        titulo={`${janela?.registro ? 'Editar' : 'Adicionar'} ${singular}`}
        descricao={definicoes[recurso].vazio}
      >
        <FormularioCadastro recurso={recurso} atual={janela?.registro} aoSalvar={fechar} />
      </JanelaEdicao>
      <JanelaEdicao
        aberta={janela?.acao === 'mesclar'}
        aoMudar={fechar}
        titulo={`Mesclar ${janela?.registro?.nome ?? ''}`}
        descricao="Os lançamentos passam para o cadastro escolhido e este é excluído. Não é possível desfazer."
      >
        {janela?.registro && <Mesclagem recurso={recurso} registro={janela.registro} aoConcluir={fechar} />}
      </JanelaEdicao>
    </>
  )
}

type PropriedadesLista = { recurso: RecursoSimples; podeEditar: boolean; aoAbrir: (janela: Janela) => void }

function Lista({ recurso, podeEditar, aoAbrir }: PropriedadesLista) {
  const { data, error, isPending, refetch } = useCadastro(recurso)
  const { mutate: excluir } = useExcluir(recurso, () => toast.success('Cadastro excluído'))
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  if (data.length === 0) return <Vazio titulo="Nada cadastrado" descricao={definicoes[recurso].vazio} />

  const registros = data as Registro[]
  const categorias = new Map(registros.filter((r) => 'paiId' in r).map((r) => [r.id, r]))
  const nomeDe = (registro: Registro) => ('paiId' in registro ? nomeCompleto(registro, categorias) : registro.nome)
  const linhas = registros
    .map((registro) => ({ registro, nome: nomeDe(registro) }))
    .toSorted((a, b) => a.nome.localeCompare(b.nome, 'pt-BR'))

  return (
    <ul className="divide-y rounded-xl border">
      {linhas.map(({ registro, nome }) => (
        <li key={registro.id} className="flex items-center gap-2 p-3 pl-4">
          <div className="min-w-0 flex-1">
            <p className="truncate font-medium">{nome}</p>
            <Detalhe recurso={recurso} registro={registro} />
          </div>
          {registro.arquivada && <Badge variant="outline">Arquivado</Badge>}
          {podeEditar && (
            <DropdownMenu>
              <DropdownMenuTrigger asChild>
                <Button variant="ghost" size="icon" aria-label={`Ações de ${registro.nome}`}>
                  <EllipsisVerticalIcon />
                </Button>
              </DropdownMenuTrigger>
              <DropdownMenuContent align="end">
                <DropdownMenuItem onSelect={() => aoAbrir({ acao: 'editar', registro })}>Editar</DropdownMenuItem>
                {recurso !== 'regras' && (
                  <DropdownMenuItem onSelect={() => aoAbrir({ acao: 'mesclar', registro })}>Mesclar com outro</DropdownMenuItem>
                )}
                <DropdownMenuItem
                  variant="destructive"
                  onSelect={() => excluir(registro, { onError: (erro) => toast.error(mensagemDe(erro)) })}
                >
                  Excluir
                </DropdownMenuItem>
              </DropdownMenuContent>
            </DropdownMenu>
          )}
        </li>
      ))}
    </ul>
  )
}

function Detalhe({ recurso, registro }: { recurso: RecursoSimples; registro: Registro }) {
  const tipo = 'tipo' in registro && definicoes[recurso].tipos.find(({ valor }) => valor === registro.tipo)?.rotulo
  const documento = 'documento' in registro && registro.documento
  const texto = [tipo, documento].filter(Boolean).join(' · ')
  return texto ? <p className="truncate text-sm text-muted-foreground">{texto}</p> : null
}

type PropriedadesMesclagem = { recurso: RecursoSimples; registro: Registro; aoConcluir: () => void }

function Mesclagem({ recurso, registro, aoConcluir }: PropriedadesMesclagem) {
  const [destino, setDestino] = useState('')
  const { data } = useCadastro(recurso)
  const { mutate, error, isPending } = useMesclar(recurso, registro, aoConcluir)
  const compativeis = (data as Registro[] | undefined)?.filter(
    (outro) => outro.id !== registro.id && (recurso !== 'categorias' || ('tipo' in outro && 'tipo' in registro && outro.tipo === registro.tipo)),
  )

  return (
    <FieldGroup>
      <Seletor rotulo="Mesclar com" valor={destino} aoMudar={setDestino} opcoes={opcoesDe(compativeis)} />
      <AvisoErro erro={error} />
      <Button variant="destructive" disabled={!destino || isPending} onClick={() => mutate(destino)}>
        Mesclar
      </Button>
    </FieldGroup>
  )
}
