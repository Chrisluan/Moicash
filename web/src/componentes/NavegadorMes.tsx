import { ChevronLeftIcon, ChevronRightIcon } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { deslocarMes, formatarMes } from '@/lib/formatos'

export function NavegadorMes({ mes, minimo = '', aoMudar }: { mes: string; minimo?: string; aoMudar: (mes: string) => void }) {
  return (
    <div className="flex items-center gap-1">
      <Button
        variant="outline"
        size="icon"
        aria-label="Mês anterior"
        disabled={mes <= minimo}
        onClick={() => aoMudar(deslocarMes(mes, -1))}
      >
        <ChevronLeftIcon />
      </Button>
      <span aria-live="polite" className="min-w-36 text-center text-sm font-medium first-letter:uppercase">
        {formatarMes(mes)}
      </span>
      <Button variant="outline" size="icon" aria-label="Próximo mês" onClick={() => aoMudar(deslocarMes(mes, 1))}>
        <ChevronRightIcon />
      </Button>
    </div>
  )
}
