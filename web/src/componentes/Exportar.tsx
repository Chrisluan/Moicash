import { useMutation } from '@tanstack/react-query'
import { DownloadIcon } from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { mensagemDe } from '@/lib/api'
import { baixar } from '@/lib/baixar'

type Formato = 'xlsx' | 'csv'
type Propriedades = { nome: string; buscar: (formato: Formato) => Promise<unknown> }

export function Exportar({ nome, buscar }: Propriedades) {
  const { mutate, isPending } = useMutation({
    mutationFn: async (formato: Formato) => baixar((await buscar(formato)) as Blob, `${nome}.${formato}`),
    onError: (erro) => toast.error(mensagemDe(erro)),
  })
  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button variant="outline" disabled={isPending} className="print:hidden">
          <DownloadIcon />
          Exportar
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end">
        <DropdownMenuItem onSelect={() => mutate('xlsx')}>Planilha (XLSX)</DropdownMenuItem>
        <DropdownMenuItem onSelect={() => mutate('csv')}>Texto separado (CSV)</DropdownMenuItem>
        <DropdownMenuItem onSelect={() => window.setTimeout(() => window.print(), 200)}>Imprimir</DropdownMenuItem>
      </DropdownMenuContent>
    </DropdownMenu>
  )
}
