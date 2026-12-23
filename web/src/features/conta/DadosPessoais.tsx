import { useMutation, useQuery } from '@tanstack/react-query'
import { toast } from 'sonner'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { api, type Esquemas, exigir, mensagemDe } from '@/lib/api'

export function DadosPessoais({ perfil }: { perfil: Esquemas['Perfil'] }) {
  const { data: opcoes } = useQuery({
    queryKey: ['opcoes-autenticacao'],
    queryFn: ({ signal }) => exigir(api.GET('/api/auth/opcoes', { signal })),
  })
  const { mutate, isPending } = useMutation({
    mutationFn: () => exigir(api.POST('/api/eu/confirmacao-email')),
    onSuccess: () => toast.success('Enviamos um novo link de confirmação'),
    onError: (erro) => toast.error(mensagemDe(erro)),
  })

  return (
    <div className="flex flex-wrap items-center gap-3">
      <div className="min-w-0 flex-1 basis-48">
        <p className="font-medium">{perfil.nome}</p>
        <p className="truncate text-sm text-muted-foreground">{perfil.email}</p>
      </div>
      <Badge variant={perfil.emailConfirmado ? 'secondary' : 'outline'}>
        {perfil.emailConfirmado ? 'E-mail confirmado' : 'E-mail não confirmado'}
      </Badge>
      {!perfil.emailConfirmado && opcoes?.emailAtivo && (
        <Button variant="outline" size="sm" disabled={isPending} onClick={() => mutate()}>
          Reenviar link
        </Button>
      )}
    </div>
  )
}
