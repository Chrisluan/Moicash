import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { Link, useLocation } from 'react-router'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoTexto } from '@/componentes/CampoTexto'
import { AvisoErro } from '@/componentes/Estados'
import { email } from '@/features/autenticacao/esquemas'
import { PaginaPublica } from '@/features/autenticacao/PaginaPublica'
import { useAposEntrar } from '@/features/autenticacao/useAposEntrar'
import { api, ErroApi, exigir } from '@/lib/api'

const esquema = z.object({ email, senha: z.string().min(1, 'Informe a senha'), codigoMfa: z.string() })

type Dados = z.infer<typeof esquema>

const entrar = ({ codigoMfa, ...dados }: Dados) =>
  exigir(api.POST('/api/auth/entrar', { body: { ...dados, codigoMfa: codigoMfa || null } }))

function pedeCodigo(erro: unknown) {
  return erro instanceof ErroApi && ['mfa_necessario', 'mfa_invalido'].includes(erro.codigo)
}

export function PaginaEntrar() {
  const { state } = useLocation()
  const aposEntrar = useAposEntrar()
  const { control, handleSubmit } = useForm<Dados>({
    resolver: zodResolver(esquema),
    defaultValues: { email: '', senha: '', codigoMfa: '' },
  })
  const { mutate, error, isPending } = useMutation({ mutationFn: entrar, onSuccess: aposEntrar })
  const mostrarCodigo = pedeCodigo(error)
  const somentePedido = error instanceof ErroApi && error.codigo === 'mfa_necessario'

  return (
    <PaginaPublica titulo="Entrar">
      <form noValidate onSubmit={handleSubmit((dados) => mutate(dados))}>
        <FieldGroup>
          <CampoTexto controle={control} nome="email" rotulo="E-mail" type="email" autoComplete="username" />
          <CampoTexto controle={control} nome="senha" rotulo="Senha" type="password" autoComplete="current-password" />
          {mostrarCodigo && (
            <CampoTexto
              controle={control}
              nome="codigoMfa"
              rotulo="Código de verificação"
              ajuda="Do aplicativo autenticador ou um código de recuperação"
              autoComplete="one-time-code"
              autoFocus
            />
          )}
          {!somentePedido && <AvisoErro erro={error} />}
          <Button type="submit" disabled={isPending}>
            Entrar
          </Button>
        </FieldGroup>
      </form>
      <Button variant="link" asChild>
        <Link to="/recuperar-senha">Esqueci minha senha</Link>
      </Button>
      <Button variant="outline" asChild>
        <Link to="/cadastrar" state={state}>
          Criar conta
        </Link>
      </Button>
    </PaginaPublica>
  )
}
