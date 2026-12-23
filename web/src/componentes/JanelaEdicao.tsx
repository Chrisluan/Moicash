import type { ReactNode } from 'react'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog'

type Propriedades = {
  aberta: boolean
  aoMudar: (aberta: boolean) => void
  titulo: string
  descricao: string
  children: ReactNode
}

export function JanelaEdicao({ aberta, aoMudar, titulo, descricao, children }: Propriedades) {
  return (
    <Dialog open={aberta} onOpenChange={aoMudar}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{titulo}</DialogTitle>
          <DialogDescription>{descricao}</DialogDescription>
        </DialogHeader>
        {children}
      </DialogContent>
    </Dialog>
  )
}
