import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { toast } from 'sonner'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoLigado } from '@/componentes/CampoLigado'
import { CampoTexto } from '@/componentes/CampoTexto'
import { CampoValor } from '@/componentes/CampoValor'
import { AvisoErro } from '@/componentes/Estados'
import { textoObrigatorio } from '@/features/autenticacao/esquemas'
import { api, type Esquemas, exigir } from '@/lib/api'

const inteiro = z.string().regex(/^\d{1,6}$/, 'Informe um número inteiro')

const esquema = z.object({
  nome: textoObrigatorio('Informe o nome'),
  precoCentavos: z.number(),
  lancamentosMes: inteiro,
  anexosMb: inteiro,
  usuariosExtras: inteiro,
  moedasExtras: inteiro,
  padrao: z.boolean(),
})

type Dados = z.infer<typeof esquema>

export function FormularioPlano({ plano, aoSalvar }: { plano: Esquemas['PlanoResumo']; aoSalvar: () => void }) {
  const consultas = useQueryClient()
  const { control, handleSubmit } = useForm<Dados>({
    resolver: zodResolver(esquema),
    defaultValues: {
      nome: plano.nome,
      precoCentavos: plano.precoCentavos,
      lancamentosMes: String(plano.lancamentosMes),
      anexosMb: String(plano.anexosMb),
      usuariosExtras: String(plano.usuariosExtras),
      moedasExtras: String(plano.moedasExtras),
      padrao: plano.padrao,
    },
  })
  const { mutate, error, isPending } = useMutation({
    mutationFn: (dados: Dados) =>
      exigir(
        api.PUT('/api/admin/planos/{id}', {
          params: { path: { id: plano.id } },
          body: {
            ...dados,
            lancamentosMes: Number(dados.lancamentosMes),
            anexosMb: Number(dados.anexosMb),
            usuariosExtras: Number(dados.usuariosExtras),
            moedasExtras: Number(dados.moedasExtras),
          },
        }),
      ),
    onSuccess: async () => {
      toast.success('Plano atualizado')
      aoSalvar()
      await consultas.invalidateQueries({ queryKey: ['admin'] })
      await consultas.invalidateQueries({ queryKey: ['plano'] })
    },
  })

  return (
    <form noValidate onSubmit={handleSubmit((dados) => mutate(dados))}>
      <FieldGroup>
        <CampoTexto controle={control} nome="nome" rotulo="Nome" autoComplete="off" />
        <CampoValor controle={control} nome="precoCentavos" rotulo="Preço por mês" />
        <div className="grid grid-cols-2 gap-4">
          <CampoTexto controle={control} nome="lancamentosMes" rotulo="Lançamentos por mês" inputMode="numeric" />
          <CampoTexto controle={control} nome="anexosMb" rotulo="Anexos (MB)" inputMode="numeric" />
          <CampoTexto controle={control} nome="usuariosExtras" rotulo="Pessoas além do dono" inputMode="numeric" />
          <CampoTexto controle={control} nome="moedasExtras" rotulo="Moedas além do real" inputMode="numeric" />
        </div>
        <CampoLigado controle={control} nome="padrao" rotulo="Usar nos espaços sem assinatura" />
        <AvisoErro erro={error} />
        <Button type="submit" disabled={isPending}>
          Salvar
        </Button>
      </FieldGroup>
    </form>
  )
}
