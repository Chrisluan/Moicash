import { ArrowDownIcon, ArrowUpIcon } from 'lucide-react'
import { useId, useState } from 'react'
import { Button } from '@/components/ui/button'
import { Label } from '@/components/ui/label'
import { Switch } from '@/components/ui/switch'
import { AvisoErro } from '@/componentes/Estados'
import { type Preferencias, type Quadro, useSalvarPreferencias } from '@/features/avisos/usePreferencias'
import { quadros } from '@/features/inicio/quadros'

type Propriedades = { preferencias: Preferencias; aoSalvar: () => void }

export function ConfigurarPainel({ preferencias, aoSalvar }: Propriedades) {
  const id = useId()
  const [ativos, setAtivos] = useState(preferencias.painel)
  const { mutate, error, isPending } = useSalvarPreferencias(preferencias, aoSalvar)
  const inativos = (Object.keys(quadros) as Quadro[]).filter((quadro) => !ativos.includes(quadro))
  const mover = (posicao: number, passo: number) =>
    setAtivos(ativos.with(posicao, ativos[posicao + passo]).with(posicao + passo, ativos[posicao]))

  return (
    <>
      <ul className="divide-y rounded-xl border">
        {[...ativos, ...inativos].map((quadro, posicao) => {
          const { titulo } = quadros[quadro]
          const ativo = ativos.includes(quadro)
          return (
            <li key={quadro} className="flex items-center gap-1 p-2 pl-3">
              <Switch
                id={`${id}-${quadro}`}
                checked={ativo}
                onCheckedChange={(ligado) => setAtivos(ligado ? [...ativos, quadro] : ativos.filter((q) => q !== quadro))}
              />
              <Label htmlFor={`${id}-${quadro}`} className="ml-2 min-w-0 flex-1">
                {titulo}
              </Label>
              <Button
                variant="ghost"
                size="icon"
                aria-label={`Subir ${titulo}`}
                disabled={!ativo || posicao === 0}
                onClick={() => mover(posicao, -1)}
              >
                <ArrowUpIcon />
              </Button>
              <Button
                variant="ghost"
                size="icon"
                aria-label={`Descer ${titulo}`}
                disabled={!ativo || posicao === ativos.length - 1}
                onClick={() => mover(posicao, 1)}
              >
                <ArrowDownIcon />
              </Button>
            </li>
          )
        })}
      </ul>
      <AvisoErro erro={error} />
      <Button disabled={isPending} onClick={() => mutate({ painel: ativos })}>
        Salvar
      </Button>
    </>
  )
}
