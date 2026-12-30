import { Dinheiro } from '@/componentes/Dinheiro'

type Grupo = { id: string | null; nome: string; valor: number }

type Propriedades = {
  grupos: Grupo[]
  moeda: string
  /** Gastos chegam como números positivos, mas são saída de dinheiro. */
  saida?: boolean
  aoAbrir: (grupo: Grupo) => void
}

export function BarrasGrupos({ grupos, moeda, saida = false, aoAbrir }: Propriedades) {
  const maior = Math.max(...grupos.map(({ valor }) => Math.abs(valor)), 1)
  return (
    <ul className="flex flex-col gap-3">
      {grupos.map((grupo) => (
        <li key={grupo.id ?? 'sem'}>
          <button
            type="button"
            className="flex w-full flex-col gap-1 rounded-sm text-left hover:bg-accent focus-visible:ring-2 focus-visible:ring-ring"
            onClick={() => aoAbrir(grupo)}
          >
            <span className="flex justify-between gap-2 text-sm">
              <span className="min-w-0 truncate">{grupo.nome}</span>
              <span className="font-medium tabular-nums">
                <Dinheiro centavos={grupo.valor} moeda={moeda} saida={saida} />
              </span>
            </span>
            <span
              aria-hidden
              className="block h-2 min-w-0.5 rounded-r-sm"
              style={{
                width: `${(Math.abs(grupo.valor) / maior) * 100}%`,
                background: saida ? 'var(--saldo-ruim)' : 'var(--saldo-bom)',
              }}
            />
          </button>
        </li>
      ))}
    </ul>
  )
}
