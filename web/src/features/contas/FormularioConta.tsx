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
import { textoObrigatorio } from '@/features/autenticacao/esquemas'
import { type Resumo, useSalvar } from '@/features/cadastros/recursos'
import { opcoesTipoConta } from '@/features/contas/tipos'
import { hojeIso } from '@/lib/formatos'

const esquema = z.object({
  nome: textoObrigatorio('Informe o nome'),
  tipo: z.enum(['corrente', 'dinheiro', 'cartao', 'poupanca', 'investimento', 'ativo', 'passivo']),
  saldoInicialCentavos: z.number(),
  saldoInicialData: z.string().min(1, 'Informe a data'),
  incluirNoTotal: z.boolean(),
  arquivada: z.boolean(),
})

type Formulario = z.infer<typeof esquema>

export function FormularioConta({ atual, aoSalvar }: { atual?: Resumo<'contas'>; aoSalvar: () => void }) {
  const moeda = atual?.moeda ?? 'BRL'
  const { control, handleSubmit } = useForm<Formulario>({
    resolver: zodResolver(esquema),
    defaultValues: {
      nome: atual?.nome ?? '',
      tipo: atual?.tipo ?? 'corrente',
      saldoInicialCentavos: atual?.saldoInicialCentavos ?? 0,
      saldoInicialData: atual?.saldoInicialData ?? hojeIso(),
      incluirNoTotal: atual?.incluirNoTotal ?? true,
      arquivada: atual?.arquivada ?? false,
    },
  })
  const { mutate, error, isPending } = useSalvar('contas', atual, aoSalvar)

  return (
    <form noValidate onSubmit={handleSubmit((dados) => mutate({ ...dados, moeda }))}>
      <FieldGroup>
        <CampoTexto controle={control} nome="nome" rotulo="Nome" autoComplete="off" />
        <CampoOpcoes controle={control} nome="tipo" rotulo="Tipo" opcoes={opcoesTipoConta} />
        <div className="grid gap-4 sm:grid-cols-2">
          <CampoValor controle={control} nome="saldoInicialCentavos" rotulo="Saldo inicial" moeda={moeda} aceitaNegativo />
          <CampoTexto controle={control} nome="saldoInicialData" rotulo="Data do saldo" type="date" />
        </div>
        <CampoLigado controle={control} nome="incluirNoTotal" rotulo="Somar no total" />
        {atual && <CampoLigado controle={control} nome="arquivada" rotulo="Arquivada" />}
        <AvisoErro erro={error} />
        <Button type="submit" disabled={isPending}>
          Salvar
        </Button>
      </FieldGroup>
    </form>
  )
}
