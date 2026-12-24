import { BookmarkIcon } from 'lucide-react'
import { useState } from 'react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { FieldGroup } from '@/components/ui/field'
import { Input } from '@/components/ui/input'
import { AvisoErro } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { type Resumo, useCadastro, useExcluir, useSalvar } from '@/features/cadastros/recursos'
import { mensagemDe } from '@/lib/api'

type Propriedades = { consulta: string; podeEditar: boolean; aoAplicar: (consulta: string) => void }

export function FiltrosSalvos({ consulta, podeEditar, aoAplicar }: Propriedades) {
  const [salvando, setSalvando] = useState(false)
  const { data: filtros } = useCadastro('filtros')
  const atual = filtros?.find((filtro) => filtro.consulta === consulta)
  const { mutate: excluir } = useExcluir('filtros', () => toast.success('Filtro excluído'))
  if (!filtros?.length && !podeEditar) return null

  return (
    <>
      <DropdownMenu>
        <DropdownMenuTrigger asChild>
          <Button variant="outline" className="print:hidden">
            <BookmarkIcon />
            {atual?.nome ?? 'Filtros salvos'}
          </Button>
        </DropdownMenuTrigger>
        <DropdownMenuContent align="end">
          {filtros?.map((filtro) => (
            <DropdownMenuItem key={filtro.id} onSelect={() => aoAplicar(filtro.consulta)}>
              {filtro.nome}
            </DropdownMenuItem>
          ))}
          {!filtros?.length && <DropdownMenuItem disabled>Nenhum filtro salvo</DropdownMenuItem>}
          {podeEditar && (
            <>
              <DropdownMenuSeparator />
              <DropdownMenuItem disabled={!consulta || atual !== undefined} onSelect={() => setSalvando(true)}>
                Salvar filtro atual
              </DropdownMenuItem>
              {atual && (
                <DropdownMenuItem
                  variant="destructive"
                  onSelect={() => excluir(atual, { onError: (erro) => toast.error(mensagemDe(erro)) })}
                >
                  Excluir “{atual.nome}”
                </DropdownMenuItem>
              )}
            </>
          )}
        </DropdownMenuContent>
      </DropdownMenu>
      <JanelaEdicao
        aberta={salvando}
        aoMudar={setSalvando}
        titulo="Salvar filtro"
        descricao="O filtro guarda busca, conta, categoria, tipo e situação, e fica disponível para todos deste espaço."
      >
        <Formulario consulta={consulta} aoSalvar={() => setSalvando(false)} />
      </JanelaEdicao>
    </>
  )
}

function Formulario({ consulta, aoSalvar }: { consulta: string; aoSalvar: () => void }) {
  const [nome, setNome] = useState('')
  const { mutate, error, isPending } = useSalvar<'filtros'>('filtros', undefined as Resumo<'filtros'> | undefined, aoSalvar)
  return (
    <form
      onSubmit={(evento) => {
        evento.preventDefault()
        mutate({ nome, consulta, arquivada: false })
      }}
    >
      <FieldGroup>
        <Input aria-label="Nome do filtro" autoFocus maxLength={120} value={nome} onChange={({ target }) => setNome(target.value)} />
        <AvisoErro erro={error} />
        <Button type="submit" disabled={!nome.trim() || isPending}>
          Salvar
        </Button>
      </FieldGroup>
    </form>
  )
}
