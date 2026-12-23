import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoLigado } from '@/componentes/CampoLigado'
import { CampoOpcoes } from '@/componentes/CampoOpcoes'
import { CampoTexto } from '@/componentes/CampoTexto'
import { CampoValor } from '@/componentes/CampoValor'
import { AvisoErro } from '@/componentes/Estados'
import { opcoesDe } from '@/features/cadastros/opcoes'
import { type Resumo, useCadastro } from '@/features/cadastros/recursos'
import type { Fatura } from '@/features/cartoes/useFaturas'
import { useSalvarLancamento } from '@/features/lancamentos/useLancamentos'
import { formatarMesCurto, hojeIso } from '@/lib/formatos'

const esquema = z.object({
  contaId: z.string().min(1, 'Escolha a conta'),
  valor: z.number().positive('Informe o valor'),
  data: z.string().min(1, 'Informe a data'),
  pago: z.boolean(),
})

type Propriedades = { cartao: Resumo<'cartoes'>; fatura: Fatura; aoSalvar: () => void }

export function FormularioPagamento({ cartao, fatura, aoSalvar }: Propriedades) {
  const { data: contas } = useCadastro('contas')
  const pagadoras = contas?.filter(({ tipo, moeda }) => tipo !== 'cartao' && moeda === cartao.moeda)
  const { control, handleSubmit } = useForm({
    resolver: zodResolver(esquema),
    defaultValues: { contaId: cartao.contaPagamentoId ?? '', valor: fatura.restanteCentavos, data: hojeIso(), pago: true },
  })
  const { mutate, error, isPending } = useSalvarLancamento(undefined, aoSalvar)

  const salvar = ({ contaId, valor, data, pago }: z.infer<typeof esquema>) =>
    mutate({
      contaId,
      descricao: `Fatura ${cartao.nome} ${formatarMesCurto(fatura.competencia)}`,
      dataPrevista: data,
      dataEfetiva: pago ? data : null,
      fatura: fatura.competencia,
      itens: [{ tipo: 'transferencia', valorCentavos: -valor, contaDestinoId: cartao.id }],
      escopo: 'este',
    })

  return (
    <form noValidate onSubmit={handleSubmit(salvar)}>
      <FieldGroup>
        <CampoOpcoes controle={control} nome="contaId" rotulo="Conta" opcoes={opcoesDe(pagadoras)} />
        <div className="grid gap-4 sm:grid-cols-2">
          <CampoValor controle={control} nome="valor" rotulo="Valor" moeda={cartao.moeda} />
          <CampoTexto controle={control} nome="data" rotulo="Data" type="date" />
        </div>
        <CampoLigado controle={control} nome="pago" rotulo="Já foi pago" />
        <AvisoErro erro={error} />
        <Button type="submit" disabled={isPending}>
          Salvar
        </Button>
      </FieldGroup>
    </form>
  )
}
