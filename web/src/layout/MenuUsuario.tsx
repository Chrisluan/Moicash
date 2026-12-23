import { useMutation, useQueryClient } from '@tanstack/react-query'
import { CircleUserIcon } from 'lucide-react'
import { Link, useNavigate } from 'react-router'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuLabel,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { api, exigir, mensagemDe } from '@/lib/api'

export function MenuUsuario({ nome }: { nome: string }) {
  const consultas = useQueryClient()
  const navegar = useNavigate()
  const { mutate: sair } = useMutation({
    mutationFn: () => exigir(api.POST('/api/auth/sair')),
    onSuccess: async () => {
      await navegar('/entrar', { replace: true })
      consultas.clear()
    },
    onError: (erro) => toast.error(mensagemDe(erro)),
  })

  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button variant="ghost" size="icon" aria-label="Minha conta">
          <CircleUserIcon />
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end" className="w-48">
        <DropdownMenuLabel className="truncate">{nome}</DropdownMenuLabel>
        <DropdownMenuSeparator />
        <DropdownMenuItem asChild>
          <Link to="/conta">Minha conta</Link>
        </DropdownMenuItem>
        <DropdownMenuItem onSelect={() => sair()}>Sair</DropdownMenuItem>
      </DropdownMenuContent>
    </DropdownMenu>
  )
}
