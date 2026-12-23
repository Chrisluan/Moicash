import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { Link } from 'react-router'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoTexto } from '@/componentes/CampoTexto'
import { AvisoErro } from '@/componentes/Estados'
import { senhaNova } from '@/features/autenticacao/esquemas'
import { PaginaPublica } from '@/features/autenticacao/PaginaPublica'
import { useTokenDoLink } from '@/features/autenticacao/useTokenDoLink'
import { api, exigir } from '@/lib/api'

const esquema = z.object({ novaSenha: senhaNova })

type Dados = z.infer<typeof esquema>

export function PaginaRedefinirSenha() {
  const token = useTokenDoLink()
  const { control, handleSubmit } = useForm<Dados>({ resolver: zodResolver(esquema), defaultValues: { novaSenha: '' } })
  const { mutate, error, isPending, isSuccess } = useMutation({
    mutationFn: ({ novaSenha }: Dados) => exigir(api.POST('/api/auth/redefinir-senha', { body: { token, novaSenha } })),
  })

  if (isSuccess) {
    return (
      <PaginaPublica titulo="Senha alterada" descricao="Encerramos as sessões abertas. Entre com a nova senha.">
        <Button asChild>
          <Link to="/entrar">Entrar</Link>
        </Button>
      </PaginaPublica>
    )
  }

  return (
    <PaginaPublica titulo="Nova senha">
      <form noValidate onSubmit={handleSubmit((dados) => mutate(dados))}>
        <FieldGroup>
          <CampoTexto
            controle={control}
            nome="novaSenha"
            rotulo="Nova senha"
            ajuda="Pelo menos 10 caracteres"
            type="password"
            autoComplete="new-password"
          />
          <AvisoErro erro={error} />
          <Button type="submit" disabled={isPending}>
            Salvar senha
          </Button>
        </FieldGroup>
      </form>
    </PaginaPublica>
  )
}
