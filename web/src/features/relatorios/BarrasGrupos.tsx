import type { Esquemas } from '@/lib/api'
import { formatarMoeda } from '@/lib/formatos'

type Propriedades = { grupos: Esquemas['GrupoResumo'][]; moeda: string }

export function BarrasGrupos({ grupos, moeda }: Propriedades) {
  const maior = Math.max(...grupos.map(({ despesasCentavos }) => Math.abs(despesasCentavos)), 1)
  return (
    <ul className="flex flex-col gap-3">
      {grupos.map(({ id, nome, despesasCentavos }) => (
        <li key={id ?? 'sem'} className="flex flex-col gap-1">
          <div className="flex justify-between gap-2 text-sm">
            <span className="min-w-0 truncate">{nome}</span>
            <span className="font-medium tabular-nums">{formatarMoeda(-despesasCentavos, moeda)}</span>
          </div>
          <div
            aria-hidden
            className="h-2 min-w-0.5 rounded-r-sm bg-chart-2"
            style={{ width: `${(Math.abs(despesasCentavos) / maior) * 100}%` }}
          />
        </li>
      ))}
    </ul>
  )
}
