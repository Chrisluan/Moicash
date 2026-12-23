import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toast } from 'sonner'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Carregando, Falha } from '@/componentes/Estados'
import { api, exigir, mensagemDe } from '@/lib/api'
import { formatarDataHora } from '@/lib/formatos'

export function SessoesAtivas() {
  const consultas = useQueryClient()
  const { data, error, isPending, refetch } = useQuery({
    queryKey: ['sessoes'],
    queryFn: ({ signal }) => exigir(api.GET('/api/eu/sessoes', { signal })),
  })
  const { mutate } = useMutation({
    mutationFn: (id: string) => exigir(api.DELETE('/api/eu/sessoes/{id}', { params: { path: { id } } })),
    onSuccess: () => consultas.invalidateQueries({ queryKey: ['sessoes'] }),
    onError: (erro) => toast.error(mensagemDe(erro)),
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />

  return (
    <ul className="divide-y">
      {data.map(({ id, agente, ip, ultimoUsoEm, atual }) => (
        <li key={id} className="flex flex-wrap items-center gap-3 py-3">
          <div className="min-w-0 flex-1 basis-48">
            <p className="truncate text-sm font-medium">{agente || 'Dispositivo desconhecido'}</p>
            <p className="text-sm text-muted-foreground">
              {ip && `${ip} · `}Último uso em {formatarDataHora(ultimoUsoEm)}
            </p>
          </div>
          {atual ? (
            <Badge variant="secondary">Esta sessão</Badge>
          ) : (
            <Button variant="outline" size="sm" onClick={() => mutate(id)}>
              Encerrar
            </Button>
          )}
        </li>
      ))}
    </ul>
  )
}
