import { Dinheiro } from '@/componentes/Dinheiro'
import { useCadastro } from '@/features/cadastros/recursos'
import type { Esquemas } from '@/lib/api'
import { formatarMoeda } from '@/lib/formatos'

type Propriedades = { regra: Esquemas['AcompanhamentoTransferencia']; detalhe?: string }

export function AndamentoTransferencia({ regra, detalhe }: Propriedades) {
  const { data: contas } = useCadastro('contas')
  const nomeDe = (id: string) => contas?.find((conta) => conta.id === id)?.nome
  const { nome, contaOrigemId, contaDestinoId, moeda, confirmadoCentavos, agendadoCentavos, acumuladoCentavos } = regra
  return (
    <div className="flex min-w-0 flex-1 flex-wrap items-center justify-between gap-x-4 gap-y-1">
      <div className="min-w-0">
        <p className="truncate font-medium">{nome}</p>
        <p className="text-sm text-muted-foreground">
          {detalhe && `${detalhe} · `}
          {nomeDe(contaOrigemId)} → {nomeDe(contaDestinoId)}
        </p>
      </div>
      <div className="tabular-nums sm:text-right">
        <p className="font-medium">
          <Dinheiro centavos={acumuladoCentavos} moeda={moeda} /> guardado no total
        </p>
        <p className="text-sm text-muted-foreground">{formatarMoeda(confirmadoCentavos, moeda)} transferido no mês</p>
        {agendadoCentavos > 0 && (
          <p className="text-sm text-muted-foreground">{formatarMoeda(agendadoCentavos, moeda)} agendado no mês</p>
        )}
      </div>
    </div>
  )
}
