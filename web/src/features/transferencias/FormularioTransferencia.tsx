import { zodResolver } from '@hookform/resolvers/zod'
import { useForm, useWatch } from 'react-hook-form'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoLigado } from '@/componentes/CampoLigado'
import { CampoOpcoes } from '@/componentes/CampoOpcoes'
import { CampoTexto } from '@/componentes/CampoTexto'
import { CampoValor } from '@/componentes/CampoValor'
import { AvisoErro } from '@/componentes/Estados'
import { textoObrigatorio } from '@/features/autenticacao/esquemas'
import { opcoesDe } from '@/features/cadastros/opcoes'
import { type Resumo, useCadastro, useSalvar } from '@/features/cadastros/recursos'

const opcoesTipo = [
  { valor: 'percentual', rotulo: 'Percentual da entrada' },
  { valor: 'valor', rotulo: 'Valor fixo' },
]

const centesimosDe = (texto: string) => Math.round(Number(texto.trim().replace(',', '.')) * 100)

const esquema = z
  .object({
    nome: textoObrigatorio('Informe o nome'),
    contaOrigemId: z.string().min(1, 'Escolha a conta de origem'),
    contaDestinoId: z.string().min(1, 'Escolha a conta de destino'),
    tipo: z.enum(['percentual', 'valor']),
    percentual: z.string(),
    valor: z.number(),
    arquivada: z.boolean(),
  })
  .refine(({ tipo, percentual }) => tipo !== 'percentual' || (centesimosDe(percentual) > 0 && centesimosDe(percentual) <= 10000), {
    path: ['percentual'],
    message: 'Informe um percentual maior que zero e até 100',
  })
  .refine(({ tipo, valor }) => tipo !== 'valor' || valor > 0, { path: ['valor'], message: 'Informe o valor' })
  .refine(({ contaOrigemId, contaDestinoId }) => contaDestinoId === '' || contaDestinoId !== contaOrigemId, {
    path: ['contaDestinoId'],
    message: 'Escolha uma conta diferente da origem',
  })

type Formulario = z.infer<typeof esquema>

function valoresDe(atual?: Resumo<'transferencias'>): Formulario {
  return {
    nome: atual?.nome ?? '',
    contaOrigemId: atual?.contaOrigemId ?? '',
    contaDestinoId: atual?.contaDestinoId ?? '',
    tipo: atual?.tipo ?? 'percentual',
    percentual: atual?.percentualCentesimos ? String(atual.percentualCentesimos / 100).replace('.', ',') : '',
    valor: atual?.valorCentavos ?? 0,
    arquivada: atual?.arquivada ?? false,
  }
}

const comoDados = ({ percentual, valor, ...dados }: Formulario) => ({
  ...dados,
  percentualCentesimos: dados.tipo === 'percentual' ? centesimosDe(percentual) : null,
  valorCentavos: dados.tipo === 'valor' ? valor : null,
})

export function FormularioTransferencia({ atual, aoSalvar }: { atual?: Resumo<'transferencias'>; aoSalvar: () => void }) {
  const { control, handleSubmit } = useForm<Formulario>({ resolver: zodResolver(esquema), defaultValues: valoresDe(atual) })
  const [tipo, contaOrigemId, contaDestinoId] = useWatch({ control, name: ['tipo', 'contaOrigemId', 'contaDestinoId'] })
  const { data: contas } = useCadastro('contas')
  const { mutate, error, isPending } = useSalvar('transferencias', atual, aoSalvar)
  const semCartao = contas?.filter((conta) => conta.tipo !== 'cartao')
  const moeda = contas?.find(({ id }) => id === contaOrigemId)?.moeda
  const destinos = semCartao?.filter((conta) => conta.id !== contaOrigemId && (!moeda || conta.moeda === moeda))

  return (
    <form noValidate onSubmit={handleSubmit((dados) => mutate(comoDados(dados)))}>
      <FieldGroup>
        <CampoTexto controle={control} nome="nome" rotulo="Nome" autoComplete="off" />
        <div className="grid gap-4 sm:grid-cols-2">
          <CampoOpcoes
            controle={control}
            nome="contaOrigemId"
            rotulo="Quando entrar em"
            opcoes={opcoesDe(semCartao, [contaOrigemId])}
          />
          <CampoOpcoes controle={control} nome="contaDestinoId" rotulo="Transferir para" opcoes={opcoesDe(destinos, [contaDestinoId])} />
          <CampoOpcoes controle={control} nome="tipo" rotulo="Quanto" opcoes={opcoesTipo} />
          {tipo === 'percentual' ? (
            <CampoTexto controle={control} nome="percentual" rotulo="Percentual (%)" inputMode="decimal" autoComplete="off" />
          ) : (
            <CampoValor controle={control} nome="valor" rotulo="Valor por entrada" moeda={moeda} />
          )}
        </div>
        {atual && <CampoLigado controle={control} nome="arquivada" rotulo="Pausada" />}
        <AvisoErro erro={error} />
        <Button type="submit" disabled={isPending}>
          Salvar
        </Button>
      </FieldGroup>
    </form>
  )
}
