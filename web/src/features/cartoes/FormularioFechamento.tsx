import { useForm } from 'react-hook-form'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoLigado } from '@/componentes/CampoLigado'
import { CampoValor } from '@/componentes/CampoValor'
import { AvisoErro } from '@/componentes/Estados'
import type { Resumo } from '@/features/cadastros/recursos'
import { type Fatura, useFechar } from '@/features/cartoes/useFaturas'
import { formatarMoeda } from '@/lib/formatos'

type Propriedades = { cartao: Resumo<'cartoes'>; fatura: Fatura; aoSalvar: () => void }

export function FormularioFechamento({ cartao, fatura, aoSalvar }: Propriedades) {
  const podeAgendar = cartao.contaPagamentoId !== null && fatura.restanteCentavos > 0 && fatura.agendadoCentavos === 0
  const { control, handleSubmit } = useForm({ defaultValues: { valorCentavos: 0, agendarPagamento: podeAgendar } })
  const { mutate, error, isPending } = useFechar(fatura, aoSalvar)

  return (
    <form noValidate onSubmit={handleSubmit((dados) => mutate(dados))}>
      <FieldGroup>
        <p className="text-sm text-muted-foreground">
          Total lançado: <span className="font-medium text-foreground">{formatarMoeda(fatura.totalCentavos, cartao.moeda)}</span>
        </p>
        <CampoValor controle={control} nome="valorCentavos" rotulo="Valor da fatura" moeda={cartao.moeda} aceitaNegativo />
        {podeAgendar && <CampoLigado controle={control} nome="agendarPagamento" rotulo="Agendar o pagamento no vencimento" />}
        <AvisoErro erro={error} />
        <Button type="submit" disabled={isPending}>
          Fechar fatura
        </Button>
      </FieldGroup>
    </form>
  )
}
