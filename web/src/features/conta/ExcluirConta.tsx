import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { useNavigate } from 'react-router'
import { toast } from 'sonner'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoTexto } from '@/componentes/CampoTexto'
import { AvisoErro } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { api, exigir } from '@/lib/api'

const PALAVRA = 'EXCLUIR'

const esquema = z.object({
  senha: z.string().min(1, 'Informe a senha'),
  codigo: z.string(),
  confirmacao: z.string().refine((texto) => texto.trim().toUpperCase() === PALAVRA, `Digite ${PALAVRA} para confirmar`),
})

type Dados = z.infer<typeof esquema>

export function ExcluirConta({ mfaAtivo }: { mfaAtivo: boolean }) {
  const [aberta, setAberta] = useState(false)
  return (
    <div className="flex flex-col items-start gap-4">
      <p className="text-sm text-muted-foreground">
        Apaga seu cadastro e os espaços em que só você participa, com todos os lançamentos e anexos. Nos espaços compartilhados, os
        dados continuam com as outras pessoas. Se quiser guardar uma cópia, exporte os dados em Lançamentos antes.
      </p>
      <Button variant="destructive" onClick={() => setAberta(true)}>
        Excluir minha conta
      </Button>
      <JanelaEdicao
        aberta={aberta}
        aoMudar={setAberta}
        titulo="Excluir minha conta"
        descricao="Não é possível desfazer nem recuperar os dados depois."
      >
        <Formulario mfaAtivo={mfaAtivo} />
      </JanelaEdicao>
    </div>
  )
}

function Formulario({ mfaAtivo }: { mfaAtivo: boolean }) {
  const consultas = useQueryClient()
  const navegar = useNavigate()
  const { control, handleSubmit } = useForm<Dados>({
    resolver: zodResolver(esquema),
    defaultValues: { senha: '', codigo: '', confirmacao: '' },
  })
  const { mutate, error, isPending } = useMutation({
    mutationFn: ({ senha, codigo }: Dados) => exigir(api.POST('/api/eu/excluir', { body: { senha, codigo: codigo || null } })),
    onSuccess: async () => {
      toast.success('Conta excluída')
      await navegar('/entrar', { replace: true })
      consultas.clear()
    },
  })

  return (
    <form noValidate onSubmit={handleSubmit((dados) => mutate(dados))}>
      <FieldGroup>
        <CampoTexto controle={control} nome="senha" rotulo="Senha" type="password" autoComplete="current-password" />
        {mfaAtivo && (
          <CampoTexto controle={control} nome="codigo" rotulo="Código do autenticador" autoComplete="one-time-code" inputMode="numeric" />
        )}
        <CampoTexto controle={control} nome="confirmacao" rotulo={`Digite ${PALAVRA} para confirmar`} autoComplete="off" />
        <AvisoErro erro={error} />
        <Button type="submit" variant="destructive" disabled={isPending}>
          Excluir definitivamente
        </Button>
      </FieldGroup>
    </form>
  )
}
