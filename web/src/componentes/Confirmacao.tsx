import type { ReactNode } from 'react'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  DialogTrigger,
} from '@/components/ui/dialog'

type Propriedades = {
  gatilho: ReactNode
  titulo: string
  descricao: string
  acao: string
  aoConfirmar: () => void
}

export function Confirmacao({ gatilho, titulo, descricao, acao, aoConfirmar }: Propriedades) {
  const [aberto, setAberto] = useState(false)
  const confirmar = () => {
    setAberto(false)
    aoConfirmar()
  }

  return (
    <Dialog open={aberto} onOpenChange={setAberto}>
      <DialogTrigger asChild>{gatilho}</DialogTrigger>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{titulo}</DialogTitle>
          <DialogDescription>{descricao}</DialogDescription>
        </DialogHeader>
        <DialogFooter>
          <Button variant="outline" onClick={() => setAberto(false)}>
            Cancelar
          </Button>
          <Button variant="destructive" onClick={confirmar}>
            {acao}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
