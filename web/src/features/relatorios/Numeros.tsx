import { type ReactNode } from 'react'
import { Card, CardContent } from '@/components/ui/card'

type Numero = { rotulo: string; valor: ReactNode }

export function ListaNumeros({ numeros }: { numeros: Numero[] }) {
  return (
    <dl className="grid gap-4 min-[420px]:grid-cols-2 lg:grid-cols-[repeat(auto-fit,minmax(9rem,1fr))]">
      {numeros.map(({ rotulo, valor }) => (
        <div key={rotulo} className="min-w-0">
          <dt className="text-sm text-muted-foreground">{rotulo}</dt>
          <dd className="text-lg font-semibold tabular-nums">{valor}</dd>
        </div>
      ))}
    </dl>
  )
}

export function CartaoNumeros({ numeros }: { numeros: Numero[] }) {
  return (
    <Card>
      <CardContent>
        <ListaNumeros numeros={numeros} />
      </CardContent>
    </Card>
  )
}
