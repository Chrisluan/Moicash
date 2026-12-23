import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { Link } from 'react-router'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoTexto } from '@/componentes/CampoTexto'
import { AvisoErro } from '@/componentes/Estados'
import { email } from '@/features/autenticacao/esquemas'
import { PaginaPublica } from '@/features/autenticacao/PaginaPublica'
import { api, exigir } from '@/lib/api'

const esquema = z.object({ email })

type Dados = z.infer<typeof esquema>

export function PaginaRecuperarSenha() {
  const { control, handleSubmit } = useForm<Dados>({ resolver: zodResolver(esquema), defaultValues: { email: '' } })
  const { mutate, error, isPending, isSuccess } = useMutation({
    mutationFn: (body: Dados) => exigir(api.POST('/api/auth/recuperar-senha', { body })),
  })

  if (isSuccess) {
    return (
      <PaginaPublica titulo="Confira seu e-mail" descricao="Se houver uma conta com esse endereço, enviamos um link válido por 1 hora.">
        <Button asChild>
          <Link to="/entrar">Voltar para a entrada</Link>
        </Button>
      </PaginaPublica>
    )
  }

  return (
    <PaginaPublica titulo="Recuperar senha" descricao="Enviaremos um link para criar uma nova senha.">
      <form noValidate onSubmit={handleSubmit((dados) => mutate(dados))}>
        <FieldGroup>
          <CampoTexto controle={control} nome="email" rotulo="E-mail" type="email" autoComplete="username" />
          <AvisoErro erro={error} />
          <Button type="submit" disabled={isPending}>
            Enviar link
          </Button>
        </FieldGroup>
      </form>
      <Button variant="link" asChild>
        <Link to="/entrar">Voltar</Link>
      </Button>
    </PaginaPublica>
  )
}
