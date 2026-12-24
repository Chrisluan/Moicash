import { zodResolver } from '@hookform/resolvers/zod'
import { useForm, useWatch } from 'react-hook-form'
import { toast } from 'sonner'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoLigado } from '@/componentes/CampoLigado'
import { CampoOpcoes } from '@/componentes/CampoOpcoes'
import { CampoTexto } from '@/componentes/CampoTexto'
import { AvisoErro } from '@/componentes/Estados'
import { textoObrigatorio } from '@/features/autenticacao/esquemas'
import { type Resumo, useExcluir, useSalvar } from '@/features/cadastros/recursos'
import { classes, opcoesClasse } from '@/features/investimentos/classes'
import { mensagemDe } from '@/lib/api'

const esquema = z.object({
  nome: textoObrigatorio('Informe o nome'),
  codigo: z.string().trim().max(20, 'Use até 20 caracteres'),
  classe: z.enum(classes),
  moeda: z.string().trim().regex(/^[A-Za-z]{3}$/, 'Informe a sigla com 3 letras, como USD'),
  arquivada: z.boolean(),
})

type Formulario = z.infer<typeof esquema>

export function FormularioAtivo({ atual, aoSalvar }: { atual?: Resumo<'ativos'>; aoSalvar: () => void }) {
  const { control, handleSubmit } = useForm<Formulario>({
    resolver: zodResolver(esquema),
    defaultValues: {
      nome: atual?.nome ?? '',
      codigo: atual?.codigo ?? '',
      classe: atual?.classe ?? 'acao',
      moeda: atual?.moeda ?? 'BRL',
      arquivada: atual?.arquivada ?? false,
    },
  })
  const classe = useWatch({ control, name: 'classe' })
  const outraMoeda = classe === 'exterior' || classe === 'imovel'
  const { mutate, error, isPending } = useSalvar('ativos', atual, aoSalvar)
  const { mutate: excluir, isPending: excluindo } = useExcluir('ativos', () => {
    toast.success('Investimento excluído')
    aoSalvar()
  })
  const salvar = ({ codigo, moeda, ...dados }: Formulario) =>
    mutate({ ...dados, codigo: codigo || null, moeda: outraMoeda ? moeda.toUpperCase() : 'BRL' })

  return (
    <form noValidate onSubmit={handleSubmit(salvar)}>
      <FieldGroup>
        <CampoTexto controle={control} nome="nome" rotulo="Nome" autoComplete="off" />
        <CampoOpcoes controle={control} nome="classe" rotulo="Classe" opcoes={opcoesClasse} />
        <CampoTexto controle={control} nome="codigo" rotulo="Código" ajuda="Como PETR4 ou BTC. Ajuda a reconhecer a nota de corretagem." autoComplete="off" />
        {outraMoeda && <CampoTexto controle={control} nome="moeda" rotulo="Moeda" autoComplete="off" />}
        {atual && <CampoLigado controle={control} nome="arquivada" rotulo="Arquivado" />}
        <AvisoErro erro={error} />
        <Button type="submit" disabled={isPending}>
          Salvar
        </Button>
        {atual && (
          <Button
            type="button"
            variant="ghost"
            disabled={excluindo}
            onClick={() => excluir(atual, { onError: (erro) => toast.error(mensagemDe(erro)) })}
          >
            Excluir
          </Button>
        )}
      </FieldGroup>
    </form>
  )
}
