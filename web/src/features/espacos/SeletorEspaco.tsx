import { useMutation, useQueryClient } from '@tanstack/react-query'
import { BuildingIcon, ChevronsUpDownIcon, PlusIcon, UserIcon } from 'lucide-react'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { toast } from 'sonner'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuRadioGroup,
  DropdownMenuRadioItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { SidebarMenu, SidebarMenuButton, SidebarMenuItem } from '@/components/ui/sidebar'
import { NovoEspaco } from '@/features/espacos/NovoEspaco'
import { api, type Esquemas, exigir, mensagemDe } from '@/lib/api'

const icones = { pessoal: UserIcon, empresarial: BuildingIcon }

export function SeletorEspaco({ perfil }: { perfil: Esquemas['Perfil'] }) {
  const [criando, setCriando] = useState(false)
  const consultas = useQueryClient()
  const navegar = useNavigate()
  const { mutate } = useMutation({
    mutationFn: (id: string) => exigir(api.POST('/api/espacos/{id}/selecionar', { params: { path: { id } } })),
    onSuccess: async () => {
      await navegar('/')
      await consultas.resetQueries()
    },
    onError: (erro) => toast.error(mensagemDe(erro)),
  })
  const Icone = icones[perfil.espacoAtual?.tipo ?? 'pessoal']

  return (
    <SidebarMenu>
      <SidebarMenuItem>
        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <SidebarMenuButton aria-label="Trocar de espaço">
              <Icone />
              <span className="truncate font-medium">{perfil.espacoAtual?.nome ?? 'Selecione um espaço'}</span>
              <ChevronsUpDownIcon className="ml-auto" />
            </SidebarMenuButton>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="start" className="w-60">
            <DropdownMenuRadioGroup value={perfil.espacoAtual?.id} onValueChange={(id) => mutate(id)}>
              {perfil.espacos.map(({ id, nome }) => (
                <DropdownMenuRadioItem key={id} value={id}>
                  {nome}
                </DropdownMenuRadioItem>
              ))}
            </DropdownMenuRadioGroup>
            <DropdownMenuSeparator />
            <DropdownMenuItem onSelect={() => setCriando(true)}>
              <PlusIcon />
              Novo espaço
            </DropdownMenuItem>
          </DropdownMenuContent>
        </DropdownMenu>
        <NovoEspaco aberto={criando} aoMudar={setCriando} />
      </SidebarMenuItem>
    </SidebarMenu>
  )
}
