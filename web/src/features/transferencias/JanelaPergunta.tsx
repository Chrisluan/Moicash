import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { DialogFooter } from '@/components/ui/dialog'
import { AvisoErro } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { useCadastro, useInvalidarFinancas } from '@/features/cadastros/recursos'
import { api, type Esquemas, exigir } from '@/lib/api'
import { formatarMoeda, formatarPercentual } from '@/lib/formatos'

type Propriedades = {
  entrada: Esquemas['LancamentoResumo']
  sugestoes: Esquemas['SugestaoTransferencia'][]
  aoFechar: () => void
}

export function JanelaPergunta({ entrada, sugestoes, aoFechar }: Propriedades) {
  const { data: contas } = useCadastro('contas')
  const invalidar = useInvalidarFinancas()
  const [recusadas, setRecusadas] = useState<string[]>([])
  const conta = (id: string) => contas?.find((candidata) => candidata.id === id)
  const moeda = conta(entrada.contaId)?.moeda
  const escolhidas = sugestoes.filter(({ regraId }) => !recusadas.includes(regraId))
  const total = escolhidas.reduce((soma, { valorCentavos }) => soma + valorCentavos, 0)
  const agendada = entrada.dataEfetiva === null
  const { mutate, error, isPending } = useMutation({
    mutationFn: () =>
      exigir(
        api.POST('/api/lancamentos/{id}/transferencias', {
          params: { path: { id: entrada.id } },
          body: { regraIds: escolhidas.map(({ regraId }) => regraId) },
        }),
      ),
    onSuccess: async () => {
      aoFechar()
      toast.success(agendada ? 'Transferência agendada' : 'Transferência lançada')
      await invalidar()
    },
  })
  const alternar = (id: string, marcada: boolean) =>
    setRecusadas(marcada ? recusadas.filter((recusada) => recusada !== id) : [...recusadas, id])

  return (
    <JanelaEdicao
      aberta
      aoMudar={aoFechar}
      titulo="Transferir parte desta entrada?"
      descricao={`${entrada.descricao}, em ${conta(entrada.contaId)?.nome ?? 'sua conta'}. ${
        agendada ? 'A transferência fica agendada para a mesma data.' : 'O sistema registra o lançamento; a transferência no banco é com você.'
      }`}
    >
      <ul className="divide-y rounded-xl border">
        {sugestoes.map(({ regraId, nome, contaDestinoId, percentualCentesimos, valorCentavos, jaAgendada }) => (
          <li key={regraId}>
            <label className="flex items-center gap-3 p-3">
              <Checkbox
                aria-label={nome}
                checked={!recusadas.includes(regraId)}
                onCheckedChange={(marcada) => alternar(regraId, marcada === true)}
              />
              <span className="min-w-0 flex-1">
                <span className="block truncate font-medium">{nome}</span>
                <span className="block text-sm text-muted-foreground">
                  {[
                    `Para ${conta(contaDestinoId)?.nome ?? 'outra conta'}`,
                    ...(percentualCentesimos ? [formatarPercentual(percentualCentesimos)] : []),
                    ...(jaAgendada ? ['já agendada'] : []),
                  ].join(' · ')}
                </span>
              </span>
              <span className="font-medium whitespace-nowrap tabular-nums">{formatarMoeda(valorCentavos, moeda)}</span>
            </label>
          </li>
        ))}
      </ul>
      <AvisoErro erro={error} />
      <DialogFooter>
        <Button variant="outline" onClick={aoFechar}>
          Agora não
        </Button>
        <Button disabled={isPending || escolhidas.length === 0} onClick={() => mutate()}>
          {agendada ? 'Agendar' : 'Transferir'} {formatarMoeda(total, moeda)}
        </Button>
      </DialogFooter>
    </JanelaEdicao>
  )
}
