import { EllipsisVerticalIcon } from 'lucide-react'
import { Button } from '@/components/ui/button'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { type Lancamento, useAcaoLancamento } from '@/features/lancamentos/useLancamentos'

export type Abrir = (acao: 'editar' | 'clonar' | 'anexos' | 'recibo' | 'excluir', lancamento: Lancamento) => void

export function AcoesLancamento({ lancamento, aoAbrir }: { lancamento: Lancamento; aoAbrir: Abrir }) {
  const { mutate } = useAcaoLancamento()
  const { id, rev, dataEfetiva, estornado, estornoDeId, itens, status } = lancamento
  const conciliado = status === 'conciliado' || itens.some(({ conciliadoDestino }) => conciliadoDestino)
  const compraFechada = lancamento.fatura?.fechada === true && lancamento.fatura.cartaoId === lancamento.contaId
  const livre = !conciliado && !estornado && !estornoDeId && !compraFechada
  const formularioAtende = itens.length === 1 || itens.every(({ tipo }) => tipo !== 'transferencia')

  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button variant="ghost" size="icon" aria-label={`Ações de ${lancamento.descricao}`}>
          <EllipsisVerticalIcon />
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end">
        {livre && !dataEfetiva && (
          <DropdownMenuItem onSelect={() => mutate({ acao: 'confirmar', id, rev })}>Confirmar</DropdownMenuItem>
        )}
        {livre && dataEfetiva && (
          <DropdownMenuItem onSelect={() => mutate({ acao: 'desconfirmar', id, rev })}>Desfazer confirmação</DropdownMenuItem>
        )}
        {livre && formularioAtende && <DropdownMenuItem onSelect={() => aoAbrir('editar', lancamento)}>Editar</DropdownMenuItem>}
        {!estornoDeId && formularioAtende && (
          <DropdownMenuItem onSelect={() => aoAbrir('clonar', lancamento)}>Clonar</DropdownMenuItem>
        )}
        <DropdownMenuItem onSelect={() => aoAbrir('anexos', lancamento)}>Anexos</DropdownMenuItem>
        {dataEfetiva && !estornado && !estornoDeId && (
          <>
            <DropdownMenuItem onSelect={() => aoAbrir('recibo', lancamento)}>Emitir recibo</DropdownMenuItem>
            <DropdownMenuItem onSelect={() => mutate({ acao: 'estornar', id, rev })}>Estornar</DropdownMenuItem>
          </>
        )}
        {!conciliado && !estornado && !compraFechada && (
          <>
            <DropdownMenuSeparator />
            <DropdownMenuItem variant="destructive" onSelect={() => aoAbrir('excluir', lancamento)}>
              Excluir
            </DropdownMenuItem>
          </>
        )}
      </DropdownMenuContent>
    </DropdownMenu>
  )
}
