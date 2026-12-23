import { formatarMoeda } from '@/lib/formatos'

type Propriedades = { grupos: { id: string | null; nome: string; valor: number }[]; moeda: string; cor: string }

export function BarrasGrupos({ grupos, moeda, cor }: Propriedades) {
  const maior = Math.max(...grupos.map(({ valor }) => Math.abs(valor)), 1)
  return (
    <ul className="flex flex-col gap-3">
      {grupos.map(({ id, nome, valor }) => (
        <li key={id ?? 'sem'} className="flex flex-col gap-1">
          <div className="flex justify-between gap-2 text-sm">
            <span className="min-w-0 truncate">{nome}</span>
            <span className="font-medium tabular-nums">{formatarMoeda(valor, moeda)}</span>
          </div>
          <div
            aria-hidden
            className="h-2 min-w-0.5 rounded-r-sm"
            style={{ width: `${(Math.abs(valor) / maior) * 100}%`, background: cor }}
          />
        </li>
      ))}
    </ul>
  )
}
