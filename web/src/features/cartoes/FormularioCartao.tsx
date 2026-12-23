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

const inteiro = (maximo: number) =>
  z.string().refine((texto) => /^\d{1,2}$/.test(texto) && Number(texto) >= 1 && Number(texto) <= maximo, `Use de 1 a ${maximo}`)

const esquema = z.object({
  nome: textoObrigatorio('Informe o nome'),
  tipoLimite: z.enum(['total', 'mensal', 'indefinido']),
  limiteCentavos: z.number(),
  diaVencimento: inteiro(31),
  diasFechamento: inteiro(28),
  contaPagamentoId: z.string(),
  titular: z.string().max(120, 'Use até 120 caracteres'),
  adicionais: z.string(),
  primeiraFatura: z.string(),
  saldoAnteriorCentavos: z.number(),
  incluirNoTotal: z.boolean(),
  arquivada: z.boolean(),
})

type Formulario = z.infer<typeof esquema>

const opcoesLimite = [
  { valor: 'total', rotulo: 'Total, com parcelas futuras' },
  { valor: 'mensal', rotulo: 'Por fatura' },
  { valor: 'indefinido', rotulo: 'Sem limite definido' },
]

export function FormularioCartao({ atual, aoSalvar }: { atual?: Resumo<'cartoes'>; aoSalvar: () => void }) {
  const moeda = atual?.moeda ?? 'BRL'
  const { data: contas } = useCadastro('contas')
  const { control, handleSubmit } = useForm<Formulario>({
    resolver: zodResolver(esquema),
    defaultValues: {
      nome: atual?.nome ?? '',
      tipoLimite: atual?.tipoLimite ?? 'total',
      limiteCentavos: atual?.limiteCentavos ?? 0,
      diaVencimento: String(atual?.diaVencimento ?? ''),
      diasFechamento: String(atual?.diasFechamento ?? 7),
      contaPagamentoId: atual?.contaPagamentoId ?? '',
      titular: atual?.titular ?? '',
      adicionais: atual?.adicionais.join(', ') ?? '',
      primeiraFatura: atual?.primeiraFatura.slice(0, 7) ?? '',
      saldoAnteriorCentavos: atual?.saldoAnteriorCentavos ?? 0,
      incluirNoTotal: atual?.incluirNoTotal ?? true,
      arquivada: atual?.arquivada ?? false,
    },
  })
  const [tipoLimite, contaPagamentoId] = useWatch({ control, name: ['tipoLimite', 'contaPagamentoId'] })
  const { mutate, error, isPending } = useSalvar('cartoes', atual, aoSalvar)
  const pagadoras = contas?.filter((conta) => conta.tipo !== 'cartao' && conta.moeda === moeda)

  const salvar = (dados: Formulario) =>
    mutate({
      ...dados,
      moeda,
      limiteCentavos: dados.tipoLimite === 'indefinido' ? null : dados.limiteCentavos,
      diaVencimento: Number(dados.diaVencimento),
      diasFechamento: Number(dados.diasFechamento),
      contaPagamentoId: dados.contaPagamentoId || null,
      titular: dados.titular || null,
      adicionais: dados.adicionais.split(',').flatMap((nome) => nome.trim() || []),
      primeiraFatura: dados.primeiraFatura ? `${dados.primeiraFatura}-01` : null,
    })

  return (
    <form noValidate onSubmit={handleSubmit(salvar)}>
      <FieldGroup>
        <CampoTexto controle={control} nome="nome" rotulo="Nome" autoComplete="off" />
        <div className="grid gap-4 sm:grid-cols-2">
          <CampoOpcoes controle={control} nome="tipoLimite" rotulo="Tipo de limite" opcoes={opcoesLimite} />
          {tipoLimite !== 'indefinido' && <CampoValor controle={control} nome="limiteCentavos" rotulo="Limite" moeda={moeda} />}
          <CampoTexto controle={control} nome="diaVencimento" rotulo="Dia do vencimento" inputMode="numeric" autoComplete="off" />
          <CampoTexto
            controle={control}
            nome="diasFechamento"
            rotulo="Fecha quantos dias antes"
            inputMode="numeric"
            autoComplete="off"
          />
        </div>
        <CampoOpcoes
          controle={control}
          nome="contaPagamentoId"
          rotulo="Conta de pagamento"
          opcoes={opcoesDe(pagadoras, [contaPagamentoId])}
          vazio="Nenhuma"
        />
        <div className="grid gap-4 sm:grid-cols-2">
          <CampoTexto
            controle={control}
            nome="primeiraFatura"
            rotulo="Primeira fatura"
            ajuda="Em branco, começa na atual"
            type="month"
          />
          <CampoValor controle={control} nome="saldoAnteriorCentavos" rotulo="Saldo devedor anterior" moeda={moeda} aceitaNegativo />
          <CampoTexto controle={control} nome="titular" rotulo="Titular" autoComplete="off" />
          <CampoTexto controle={control} nome="adicionais" rotulo="Adicionais" ajuda="Separe os nomes com vírgula" autoComplete="off" />
        </div>
        <CampoLigado controle={control} nome="incluirNoTotal" rotulo="Somar no total" />
        {atual && <CampoLigado controle={control} nome="arquivada" rotulo="Arquivado" />}
        <AvisoErro erro={error} />
        <Button type="submit" disabled={isPending}>
          Salvar
        </Button>
      </FieldGroup>
    </form>
  )
}
