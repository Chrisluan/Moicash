import { WalletIcon } from 'lucide-react'
import { Button } from '@/components/ui/button'
import {
  DropdownMenu,
  DropdownMenuCheckboxItem,
  DropdownMenuContent,
  DropdownMenuLabel,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import type { useContasDoGrafico } from '@/features/inicio/useContasDoGrafico'

type Propriedades = Pick<ReturnType<typeof useContasDoGrafico>, 'opcoes' | 'marcadas' | 'alternar'>

export function SeletorContasDoGrafico({ opcoes, marcadas, alternar }: Propriedades) {
  if (opcoes.length < 2) return null
  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button variant="outline" size="sm">
          <WalletIcon />
          Contas ({marcadas.length} de {opcoes.length})
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end">
        <DropdownMenuLabel>Somar no gráfico</DropdownMenuLabel>
        {opcoes.map(({ id, nome }) => (
          <DropdownMenuCheckboxItem
            key={id}
            checked={marcadas.includes(id)}
            disabled={marcadas.length === 1 && marcadas.includes(id)}
            onCheckedChange={() => alternar(id)}
            onSelect={(evento) => evento.preventDefault()}
          >
            {nome}
          </DropdownMenuCheckboxItem>
        ))}
      </DropdownMenuContent>
    </DropdownMenu>
  )
}
