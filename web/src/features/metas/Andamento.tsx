import { Badge } from '@/components/ui/badge'
import { Progress } from '@/components/ui/progress'
import { rotulosTipoMeta } from '@/features/metas/tipos'
import type { Esquemas } from '@/lib/api'
import { formatarMoeda } from '@/lib/formatos'

const percentual = new Intl.NumberFormat('pt-BR', { style: 'percent', maximumFractionDigits: 0 })

export function Andamento({ meta }: { meta: Esquemas['AcompanhamentoMeta'] }) {
  const { nome, tipo, teto, moeda, planejadoCentavos, confirmadoCentavos, projetadoCentavos } = meta
  const fracao = confirmadoCentavos / planejadoCentavos
  const formatar = (valor: number) => formatarMoeda(valor, moeda)
  return (
    <div className="flex min-w-0 flex-1 flex-col gap-2">
      <div className="flex flex-wrap items-center justify-between gap-x-4 gap-y-1">
        <div className="min-w-0">
          <p className="truncate font-medium">{nome}</p>
          <p className="text-sm text-muted-foreground">{rotulosTipoMeta[tipo]}</p>
        </div>
        <Situacao teto={teto} confirmado={confirmadoCentavos} projetado={projetadoCentavos} planejado={planejadoCentavos} />
      </div>
      <Progress aria-label={`${nome}: ${percentual.format(fracao)}`} value={Math.min(Math.max(fracao, 0), 1) * 100} className="h-2" />
      <p className="flex flex-wrap justify-between gap-x-4 text-sm tabular-nums">
        <span>
          {formatar(confirmadoCentavos)} de {formatar(planejadoCentavos)} ({percentual.format(fracao)})
        </span>
        <span className="text-muted-foreground">{formatar(projetadoCentavos)} projetado</span>
      </p>
    </div>
  )
}

function Situacao({ teto, confirmado, projetado, planejado }: { teto: boolean; confirmado: number; projetado: number; planejado: number }) {
  if (teto && confirmado > planejado) return <Badge variant="destructive">Acima do limite</Badge>
  if (teto && projetado > planejado) return <Badge variant="outline">Vai passar do limite</Badge>
  if (!teto && confirmado >= planejado) return <Badge>Atingida</Badge>
  return null
}
