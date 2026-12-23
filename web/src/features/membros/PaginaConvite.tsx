import { useMutation } from '@tanstack/react-query'
import { Link } from 'react-router'
import { Button } from '@/components/ui/button'
import { AvisoErro, Carregando } from '@/componentes/Estados'
import { PaginaPublica } from '@/features/autenticacao/PaginaPublica'
import { useAposEntrar } from '@/features/autenticacao/useAposEntrar'
import { useTokenDoLink } from '@/features/autenticacao/useTokenDoLink'
import { usePerfil } from '@/features/conta/usePerfil'
import { api, exigir } from '@/lib/api'

export function PaginaConvite() {
  const token = useTokenDoLink()
  const { data: perfil, isPending: verificando } = usePerfil()
  const aposAceitar = useAposEntrar()
  const { mutate, error, isPending } = useMutation({
    mutationFn: () => exigir(api.POST('/api/convites/aceitar', { body: { token } })),
    onSuccess: aposAceitar,
  })

  if (verificando) {
    return (
      <PaginaPublica titulo="Convite">
        <Carregando />
      </PaginaPublica>
    )
  }

  if (!perfil) {
    const state = { destino: `/convite#${token}` }
    return (
      <PaginaPublica titulo="Você recebeu um convite" descricao="Entre ou crie uma conta com o e-mail que recebeu o convite.">
        <Button asChild>
          <Link to="/entrar" state={state}>
            Entrar
          </Link>
        </Button>
        <Button variant="outline" asChild>
          <Link to="/cadastrar" state={state}>
            Criar conta
          </Link>
        </Button>
      </PaginaPublica>
    )
  }

  return (
    <PaginaPublica titulo="Você recebeu um convite" descricao={`Você vai participar como ${perfil.email}.`}>
      <AvisoErro erro={error} />
      <Button onClick={() => mutate()} disabled={isPending}>
        Aceitar convite
      </Button>
      <Button variant="outline" asChild>
        <Link to="/">Agora não</Link>
      </Button>
    </PaginaPublica>
  )
}
