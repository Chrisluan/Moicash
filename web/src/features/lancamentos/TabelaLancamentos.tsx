import { type ColumnDef, type OnChangeFn, type RowSelectionState, rowSelectionFeature, tableFeatures, useTable } from '@tanstack/react-table'
import { PaperclipIcon } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { type Abrir, AcoesLancamento } from '@/features/lancamentos/AcoesLancamento'
import { SeloStatus } from '@/features/lancamentos/SeloStatus'
import type { Lancamento } from '@/features/lancamentos/useLancamentos'
import { useIsMobile } from '@/hooks/use-mobile'
import { formatarComSinal, formatarData, formatarMesCurto, formatarMoeda } from '@/lib/formatos'

export type Selecao = RowSelectionState
export type Nomes = { contas: Map<string, { nome: string; moeda: string }>; categorias: Map<string, string> }

type Propriedades = {
  lancamentos: Lancamento[]
  nomes: Nomes
  podeEditar: boolean
  selecao: Selecao
  aoSelecionar: OnChangeFn<Selecao>
  aoAbrir: Abrir
}

const features = tableFeatures({ rowSelectionFeature })

type Coluna = ColumnDef<typeof features, Lancamento>

const classesColuna: Record<string, string> = {
  descricao: 'w-full max-w-0 min-w-40',
  conta: 'hidden lg:table-cell',
  valor: 'text-right',
}

function resumirItens({ itens }: Lancamento, { contas, categorias }: Nomes) {
  if (itens.length > 1) return `${itens.length} itens`
  const [{ tipo, categoriaId, contaDestinoId }] = itens
  if (tipo === 'transferencia') return `Para ${contas.get(contaDestinoId ?? '')?.nome ?? 'outra conta'}`
  return categorias.get(categoriaId ?? '') ?? 'Sem categoria'
}

function Descricao({ lancamento, nomes, aoAbrir }: { lancamento: Lancamento; nomes: Nomes; aoAbrir: Abrir }) {
  const { serie, fatura, estornado, estornoDeId } = lancamento
  const detalhes = [
    resumirItens(lancamento, nomes),
    serie?.parcelas && `${serie.seq}/${serie.parcelas}`,
    serie?.tipo === 'fixa' && 'Fixo',
    fatura && `Fatura ${formatarMesCurto(fatura.competencia)}`,
    estornado && 'Estornado',
    estornoDeId && 'Estorno',
  ]
  return (
    <div className="flex min-w-0 items-center gap-2">
      <div className="min-w-0">
        <p className="truncate font-medium">{lancamento.descricao}</p>
        <p className="truncate text-sm text-muted-foreground">{detalhes.filter(Boolean).join(' · ')}</p>
      </div>
      {lancamento.anexos.length > 0 && (
        <Button
          variant="ghost"
          size="icon"
          aria-label={`Ver anexos de ${lancamento.descricao}`}
          onClick={() => aoAbrir('anexos', lancamento)}
        >
          <PaperclipIcon />
        </Button>
      )}
    </div>
  )
}

function Valor({ lancamento, nomes }: { lancamento: Lancamento; nomes: Nomes }) {
  const moeda = nomes.contas.get(lancamento.contaId)?.moeda
  const transferencia = lancamento.itens.every(({ tipo }) => tipo === 'transferencia')
  const cor = !transferencia && lancamento.valorCentavos > 0 ? 'text-emerald-700 dark:text-emerald-400' : ''
  return (
    <span className={`font-medium whitespace-nowrap tabular-nums ${cor}`}>
      {transferencia ? formatarMoeda(Math.abs(lancamento.valorCentavos), moeda) : formatarComSinal(lancamento.valorCentavos, moeda)}
    </span>
  )
}

export function TabelaLancamentos({ lancamentos, nomes, podeEditar, selecao, aoSelecionar, aoAbrir }: Propriedades) {
  const celular = useIsMobile()
  const colunas: Coluna[] = [
    { id: 'data', header: 'Data', cell: ({ row }) => formatarData(row.original.dataEfetiva ?? row.original.dataPrevista) },
    { id: 'descricao', header: 'Descrição', cell: ({ row }) => <Descricao lancamento={row.original} nomes={nomes} aoAbrir={aoAbrir} /> },
    { id: 'conta', header: 'Conta', cell: ({ row }) => nomes.contas.get(row.original.contaId)?.nome },
    { id: 'status', header: 'Situação', cell: ({ row }) => <SeloStatus status={row.original.status} /> },
    { id: 'valor', header: 'Valor', cell: ({ row }) => <Valor lancamento={row.original} nomes={nomes} /> },
  ]
  const tabela = useTable({
    features,
    data: lancamentos,
    columns: colunas,
    getRowId: (lancamento) => lancamento.id,
    state: { rowSelection: selecao },
    onRowSelectionChange: aoSelecionar,
  })
  const linhas = tabela.getRowModel().rows

  if (celular) {
    return (
      <ul className="divide-y rounded-xl border">
        {linhas.map((linha) => (
          <li key={linha.id} className="flex items-center gap-3 p-3">
            {podeEditar && (
              <Checkbox
                aria-label={`Selecionar ${linha.original.descricao}`}
                checked={linha.getIsSelected()}
                onCheckedChange={(marcada) => linha.toggleSelected(marcada === true)}
              />
            )}
            <div className="min-w-0 flex-1">
              <Descricao lancamento={linha.original} nomes={nomes} aoAbrir={aoAbrir} />
              <p className="text-sm text-muted-foreground">
                {formatarData(linha.original.dataEfetiva ?? linha.original.dataPrevista)}
              </p>
            </div>
            <div className="flex flex-col items-end gap-1">
              <Valor lancamento={linha.original} nomes={nomes} />
              <SeloStatus status={linha.original.status} />
            </div>
            {podeEditar && <AcoesLancamento lancamento={linha.original} aoAbrir={aoAbrir} />}
          </li>
        ))}
      </ul>
    )
  }

  return (
    <div className="rounded-xl border">
      <Table>
        <TableHeader>
          {tabela.getHeaderGroups().map((grupo) => (
            <TableRow key={grupo.id}>
              {podeEditar && (
                <TableHead className="w-10 pl-4">
                  <Checkbox
                    aria-label="Selecionar todos"
                    checked={tabela.getIsAllRowsSelected()}
                    onCheckedChange={(marcada) => tabela.toggleAllRowsSelected(marcada === true)}
                  />
                </TableHead>
              )}
              {grupo.headers.map((cabecalho) => (
                <TableHead key={cabecalho.id} className={classesColuna[cabecalho.column.id]}>
                  <tabela.FlexRender header={cabecalho} />
                </TableHead>
              ))}
              {podeEditar && <TableHead className="w-10" />}
            </TableRow>
          ))}
        </TableHeader>
        <TableBody>
          {linhas.map((linha) => (
            <TableRow key={linha.id} data-state={linha.getIsSelected() ? 'selected' : undefined}>
              {podeEditar && (
                <TableCell className="pl-4">
                  <Checkbox
                    aria-label={`Selecionar ${linha.original.descricao}`}
                    checked={linha.getIsSelected()}
                    onCheckedChange={(marcada) => linha.toggleSelected(marcada === true)}
                  />
                </TableCell>
              )}
              {linha.getAllCells().map((celula) => (
                <TableCell key={celula.id} className={classesColuna[celula.column.id]}>
                  <tabela.FlexRender cell={celula} />
                </TableCell>
              ))}
              {podeEditar && (
                <TableCell>
                  <AcoesLancamento lancamento={linha.original} aoAbrir={aoAbrir} />
                </TableCell>
              )}
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </div>
  )
}
