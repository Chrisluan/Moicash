import { type ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { Table, TableBody, TableCell, TableFooter, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { useIsMobile } from '@/hooks/use-mobile'

export type Linha = { id: string; titulo: string; detalhe?: string; valores: ReactNode[]; aoAbrir?: () => void }

type Propriedades = { colunas: [string, ...string[]]; linhas: Linha[]; total?: ReactNode[] }

export function TabelaRelatorio({ colunas: [primeira, ...demais], linhas, total }: Propriedades) {
  const celular = useIsMobile()
  if (celular) {
    const todas: Linha[] = total ? [...linhas, { id: 'total', titulo: 'Total', valores: total }] : linhas
    return (
      <ul className="divide-y rounded-xl border">
        {todas.map((linha) => (
          <li key={linha.id} className="flex flex-col gap-2 p-3">
            <Titulo linha={linha} />
            <dl className="grid gap-1 text-sm">
              {linha.valores.map((valor, indice) => (
                <div key={demais[indice]} className="flex justify-between gap-2">
                  <dt className="text-muted-foreground">{demais[indice]}</dt>
                  <dd className="tabular-nums">{valor}</dd>
                </div>
              ))}
            </dl>
          </li>
        ))}
      </ul>
    )
  }

  return (
    <div className="rounded-xl border">
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead className="pl-4">{primeira}</TableHead>
            {demais.map((coluna) => (
              <TableHead key={coluna} className="text-right last:pr-4">
                {coluna}
              </TableHead>
            ))}
          </TableRow>
        </TableHeader>
        <TableBody>
          {linhas.map((linha) => (
            <TableRow key={linha.id}>
              <TableCell className="max-w-80 min-w-40 pl-4">
                <Titulo linha={linha} />
              </TableCell>
              <Valores valores={linha.valores} colunas={demais} />
            </TableRow>
          ))}
        </TableBody>
        {total && (
          <TableFooter>
            <TableRow>
              <TableCell className="pl-4">Total</TableCell>
              <Valores valores={total} colunas={demais} />
            </TableRow>
          </TableFooter>
        )}
      </Table>
    </div>
  )
}

function Titulo({ linha: { titulo, detalhe, aoAbrir } }: { linha: Linha }) {
  return (
    <div className="min-w-0">
      {aoAbrir ? (
        <Button variant="link" className="h-auto max-w-full justify-start p-0 text-foreground underline" onClick={aoAbrir}>
          <span className="truncate">{titulo}</span>
        </Button>
      ) : (
        <p className="truncate font-medium">{titulo}</p>
      )}
      {detalhe && <p className="text-sm whitespace-normal text-muted-foreground">{detalhe}</p>}
    </div>
  )
}

function Valores({ valores, colunas }: { valores: ReactNode[]; colunas: string[] }) {
  return valores.map((valor, indice) => (
    <TableCell key={colunas[indice]} className="text-right tabular-nums last:pr-4">
      {valor}
    </TableCell>
  ))
}
