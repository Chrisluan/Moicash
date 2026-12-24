import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoOpcoes } from '@/componentes/CampoOpcoes'
import { CampoTexto } from '@/componentes/CampoTexto'
import { CampoValor } from '@/componentes/CampoValor'
import { AvisoErro } from '@/componentes/Estados'
import { textoObrigatorio } from '@/features/autenticacao/esquemas'
import { type Resumo, useSalvar } from '@/features/cadastros/recursos'

const variacao = z
  .string()
  .trim()
  .regex(/^-?\d{1,4}([.,]\d{1,2})?$/, 'Informe um percentual, como 10 ou -5,5')

const esquema = z.object({
  nome: textoObrigatorio('Informe o nome'),
  mesesBase: z.string(),
  variacaoReceitas: variacao,
  variacaoDespesas: variacao,
  receitaExtra: z.number(),
  despesaExtra: z.number(),
})

type Formulario = z.infer<typeof esquema>

const paraTexto = (centesimos = 0) => String(centesimos / 100).replace('.', ',')
const paraCentesimos = (texto: string) => Math.round(Number(texto.replace(',', '.')) * 100)

export function FormularioCenario({ atual, aoSalvar }: { atual?: Resumo<'cenarios'>; aoSalvar: () => void }) {
  const { control, handleSubmit } = useForm<Formulario>({
    resolver: zodResolver(esquema),
    defaultValues: {
      nome: atual?.nome ?? '',
      mesesBase: String(atual?.mesesBase ?? 3),
      variacaoReceitas: paraTexto(atual?.variacaoReceitas),
      variacaoDespesas: paraTexto(atual?.variacaoDespesas),
      receitaExtra: atual?.receitaExtraCentavos ?? 0,
      despesaExtra: atual?.despesaExtraCentavos ?? 0,
    },
  })
  const { mutate, error, isPending } = useSalvar('cenarios', atual, aoSalvar)
  const salvar = (dados: Formulario) =>
    mutate({
      nome: dados.nome,
      mesesBase: Number(dados.mesesBase),
      variacaoReceitas: paraCentesimos(dados.variacaoReceitas),
      variacaoDespesas: paraCentesimos(dados.variacaoDespesas),
      receitaExtraCentavos: dados.receitaExtra,
      despesaExtraCentavos: dados.despesaExtra,
      arquivada: false,
    })

  return (
    <form noValidate onSubmit={handleSubmit(salvar)}>
      <FieldGroup>
        <CampoTexto controle={control} nome="nome" rotulo="Nome" autoComplete="off" />
        <CampoOpcoes
          controle={control}
          nome="mesesBase"
          rotulo="Partir da média de"
          opcoes={['3', '6', '12'].map((meses) => ({ valor: meses, rotulo: `${meses} meses` }))}
        />
        <div className="grid gap-4 sm:grid-cols-2">
          <CampoTexto controle={control} nome="variacaoReceitas" rotulo="Mudar receitas em (%)" autoComplete="off" />
          <CampoTexto controle={control} nome="variacaoDespesas" rotulo="Mudar despesas em (%)" autoComplete="off" />
          <CampoValor controle={control} nome="receitaExtra" rotulo="Receita a mais por mês" />
          <CampoValor controle={control} nome="despesaExtra" rotulo="Despesa a mais por mês" />
        </div>
        <AvisoErro erro={error} />
        <Button type="submit" disabled={isPending}>
          Salvar
        </Button>
      </FieldGroup>
    </form>
  )
}
