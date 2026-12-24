import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { useNavigate } from 'react-router'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoTexto } from '@/componentes/CampoTexto'
import { AvisoErro, Carregando } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { textoObrigatorio } from '@/features/autenticacao/esquemas'
import { useCadastro } from '@/features/cadastros/recursos'
import { usePerfil } from '@/features/conta/usePerfil'
import type { Lancamento } from '@/features/lancamentos/useLancamentos'
import { api, exigir } from '@/lib/api'

const documento = z.string().max(18, 'Use até 18 caracteres')

const esquema = z.object({
  pagador: textoObrigatorio('Informe quem pagou'),
  pagadorDocumento: documento,
  recebedor: textoObrigatorio('Informe quem recebeu'),
  recebedorDocumento: documento,
  referente: z.string().trim().min(1, 'Informe a que se refere').max(300, 'Use até 300 caracteres'),
})

type Dados = z.infer<typeof esquema>

export function EmitirRecibo({ lancamento, aoFechar }: { lancamento: Lancamento; aoFechar: () => void }) {
  const { data: contatos } = useCadastro('contatos')
  const { data: perfil } = usePerfil()
  const contato = contatos?.find(({ id }) => id === lancamento.contatoId)
  const eu = { nome: perfil?.nome ?? '', documento: '' }
  const outro = { nome: contato?.nome ?? '', documento: contato?.documento ?? '' }
  const [pagador, recebedor] = lancamento.valorCentavos > 0 ? [outro, eu] : [eu, outro]

  return (
    <JanelaEdicao aberta aoMudar={aoFechar} titulo="Emitir recibo" descricao="O valor e a data vêm do lançamento.">
      {contatos ? (
        <Formulario
          lancamentoId={lancamento.id}
          iniciais={{
            pagador: pagador.nome,
            pagadorDocumento: pagador.documento,
            recebedor: recebedor.nome,
            recebedorDocumento: recebedor.documento,
            referente: lancamento.descricao,
          }}
        />
      ) : (
        <Carregando />
      )}
    </JanelaEdicao>
  )
}

function Formulario({ lancamentoId, iniciais }: { lancamentoId: string; iniciais: Dados }) {
  const navegar = useNavigate()
  const consultas = useQueryClient()
  const { control, handleSubmit } = useForm<Dados>({ resolver: zodResolver(esquema), defaultValues: iniciais })
  const { mutate, error, isPending } = useMutation({
    mutationFn: (dados: Dados) =>
      exigir(
        api.POST('/api/lancamentos/{id}/recibos', {
          params: { path: { id: lancamentoId } },
          body: {
            ...dados,
            pagadorDocumento: dados.pagadorDocumento || null,
            recebedorDocumento: dados.recebedorDocumento || null,
          },
        }),
      ),
    onSuccess: async ({ id }) => {
      await navegar(`/recibos/${id}`)
      await consultas.invalidateQueries({ queryKey: ['recibos'] })
    },
  })

  return (
    <form noValidate onSubmit={handleSubmit((dados) => mutate(dados))}>
      <FieldGroup>
        <CampoTexto controle={control} nome="pagador" rotulo="Quem pagou" autoComplete="off" />
        <CampoTexto controle={control} nome="pagadorDocumento" rotulo="CPF ou CNPJ de quem pagou" autoComplete="off" />
        <CampoTexto controle={control} nome="recebedor" rotulo="Quem recebeu" autoComplete="off" />
        <CampoTexto controle={control} nome="recebedorDocumento" rotulo="CPF ou CNPJ de quem recebeu" autoComplete="off" />
        <CampoTexto controle={control} nome="referente" rotulo="Referente a" autoComplete="off" />
        <AvisoErro erro={error} />
        <Button type="submit" disabled={isPending}>
          Emitir
        </Button>
      </FieldGroup>
    </form>
  )
}
