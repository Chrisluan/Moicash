import { Badge } from '@/components/ui/badge'
import { rotulosStatus } from '@/features/lancamentos/rotulos'
import type { Esquemas } from '@/lib/api'

const variantes = { agendado: 'outline', pendente: 'destructive', confirmado: 'secondary', conciliado: 'default' } as const

export function SeloStatus({ status }: { status: Esquemas['StatusLancamento'] }) {
  return <Badge variant={variantes[status]}>{rotulosStatus[status]}</Badge>
}
