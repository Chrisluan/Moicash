import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Link } from 'react-router'
import { Button } from '@/components/ui/button'
import { AvisoErro } from '@/componentes/Estados'
import { PaginaPublica } from '@/features/autenticacao/PaginaPublica'
import { useTokenDoLink } from '@/features/autenticacao/useTokenDoLink'
import { api, exigir } from '@/lib/api'

export function PaginaConfirmarEmail() {
  const token = useTokenDoLink()
  const consultas = useQueryClient()
  const { mutate, error, isPending, isSuccess } = useMutation({
    mutationFn: () => exigir(api.POST('/api/auth/confirmar-email', { body: { token } })),
    onSuccess: () => consultas.invalidateQueries({ queryKey: ['eu'] }),
  })

  if (isSuccess) {
    return (
      <PaginaPublica titulo="E-mail confirmado">
        <Button asChild>
          <Link to="/">Continuar</Link>
        </Button>
      </PaginaPublica>
    )
  }

  return (
    <PaginaPublica titulo="Confirmar e-mail" descricao="Confirme que este endereço é seu.">
      <AvisoErro erro={error} />
      <Button onClick={() => mutate()} disabled={isPending}>
        Confirmar
      </Button>
    </PaginaPublica>
  )
}
