import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { Link, useLocation } from 'react-router'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoOpcoes } from '@/componentes/CampoOpcoes'
import { CampoTexto } from '@/componentes/CampoTexto'
import { AvisoErro } from '@/componentes/Estados'
import { email, senhaNova, textoObrigatorio } from '@/features/autenticacao/esquemas'
import { PaginaPublica } from '@/features/autenticacao/PaginaPublica'
import { useAposEntrar } from '@/features/autenticacao/useAposEntrar'
import { opcoesTipo, tipoEspaco } from '@/features/espacos/tipos'
import { api, exigir } from '@/lib/api'

const esquema = z.object({
  nome: textoObrigatorio('Informe seu nome'),
  email,
  senha: senhaNova,
  nomeEspaco: textoObrigatorio('Dê um nome ao espaço'),
  tipoEspaco,
})

type Dados = z.infer<typeof esquema>

export function PaginaCadastrar() {
  const { state } = useLocation()
  const aposEntrar = useAposEntrar()
  const { control, handleSubmit } = useForm<Dados>({
    resolver: zodResolver(esquema),
    defaultValues: { nome: '', email: '', senha: '', nomeEspaco: 'Minhas finanças', tipoEspaco: 'pessoal' },
  })
  const { mutate, error, isPending } = useMutation({
    mutationFn: (body: Dados) => exigir(api.POST('/api/auth/cadastrar', { body })),
    onSuccess: aposEntrar,
  })

  return (
    <PaginaPublica titulo="Criar conta">
      <form noValidate onSubmit={handleSubmit((dados) => mutate(dados))}>
        <FieldGroup>
          <CampoTexto controle={control} nome="nome" rotulo="Seu nome" autoComplete="name" />
          <CampoTexto controle={control} nome="email" rotulo="E-mail" type="email" autoComplete="username" />
          <CampoTexto
            controle={control}
            nome="senha"
            rotulo="Senha"
            ajuda="Pelo menos 10 caracteres"
            type="password"
            autoComplete="new-password"
          />
          <CampoTexto controle={control} nome="nomeEspaco" rotulo="Nome do espaço" />
          <CampoOpcoes controle={control} nome="tipoEspaco" rotulo="Tipo do espaço" opcoes={opcoesTipo} />
          <AvisoErro erro={error} />
          <Button type="submit" disabled={isPending}>
            Criar conta
          </Button>
        </FieldGroup>
      </form>
      <Button variant="link" asChild>
        <Link to="/entrar" state={state}>
          Já tenho conta
        </Link>
      </Button>
    </PaginaPublica>
  )
}
