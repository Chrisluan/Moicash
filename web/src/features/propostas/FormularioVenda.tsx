import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoOpcoes } from '@/componentes/CampoOpcoes'
import { CampoTexto } from '@/componentes/CampoTexto'
import { AvisoErro } from '@/componentes/Estados'
import { opcoesCategoria, opcoesDe } from '@/features/cadastros/opcoes'
import { useCadastro, useInvalidarFinancas } from '@/features/cadastros/recursos'
import { alvoDe, type Proposta } from '@/features/propostas/situacoes'
import { api, exigir } from '@/lib/api'
import { hojeIso } from '@/lib/formatos'

const esquema = z.object({
  contaId: z.string().min(1, 'Escolha a conta'),
  categoriaId: z.string(),
  primeiroVencimento: z.string().min(1, 'Informe a data'),
  parcelas: z.string().regex(/^([1-9]|[1-9]\d|[1-3]\d\d|4[0-7]\d|480)$/, 'Use de 1 a 480 parcelas'),
})

type Formulario = z.infer<typeof esquema>

export function FormularioVenda({ proposta, aoVender }: { proposta: Proposta; aoVender: () => void }) {
  const { control, handleSubmit } = useForm<Formulario>({
    resolver: zodResolver(esquema),
    defaultValues: { contaId: '', categoriaId: '', primeiroVencimento: hojeIso(), parcelas: '1' },
  })
  const { data: contas } = useCadastro('contas')
  const { data: categorias } = useCadastro('categorias')
  const invalidar = useInvalidarFinancas()
  const { mutate, error, isPending } = useMutation({
    mutationFn: ({ contaId, categoriaId, primeiroVencimento, parcelas }: Formulario) =>
      exigir(
        api.POST('/api/propostas/{id}/vender', {
          params: alvoDe(proposta),
          body: { contaId, categoriaId: categoriaId || null, primeiroVencimento, parcelas: Number(parcelas) },
        }),
      ),
    onSuccess: async () => {
      aoVender()
      await invalidar()
    },
  })

  return (
    <form noValidate onSubmit={handleSubmit((dados) => mutate(dados))}>
      <FieldGroup>
        <CampoOpcoes
          controle={control}
          nome="contaId"
          rotulo="Receber em"
          opcoes={opcoesDe(contas?.filter(({ moeda, tipo }) => moeda === 'BRL' && tipo !== 'cartao'))}
        />
        <CampoOpcoes controle={control} nome="categoriaId" rotulo="Categoria" opcoes={opcoesCategoria(categorias, 'receita')} vazio="Sem categoria" />
        <div className="grid gap-4 sm:grid-cols-2">
          <CampoTexto controle={control} nome="primeiroVencimento" rotulo="Primeiro vencimento" type="date" />
          <CampoTexto controle={control} nome="parcelas" rotulo="Parcelas mensais" inputMode="numeric" autoComplete="off" />
        </div>
        <AvisoErro erro={error} />
        <Button type="submit" disabled={isPending}>
          Registrar venda
        </Button>
      </FieldGroup>
    </form>
  )
}
