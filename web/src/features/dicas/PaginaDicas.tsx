import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { LightbulbIcon } from 'lucide-react'
import { type FormEvent, useId, useState } from 'react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Carregando, Falha } from '@/componentes/Estados'
import { usePerfil } from '@/features/conta/usePerfil'
import { administra } from '@/features/membros/papeis'
import { api, type Esquemas, exigir, mensagemDe } from '@/lib/api'

export function PaginaDicas() {
  return (
    <>
      <div>
        <h1 className="text-2xl font-semibold tracking-tight">Dicas</h1>
        <p className="text-sm text-muted-foreground">O que fazer agora e orientações gerais, escritas pela IA do Google.</p>
      </div>
      <Conteudo />
    </>
  )
}

function Conteudo() {
  const { data: perfil } = usePerfil()
  const { data, error, isPending, refetch } = useQuery({
    queryKey: ['ia', perfil?.espacoAtual?.id],
    queryFn: ({ signal }) => exigir(api.GET('/api/ia', { signal })),
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />

  const administrador = administra(perfil?.espacoAtual?.papel)
  return (
    <>
      {data.configurada ? (
        <Gerador />
      ) : (
        !administrador && <p>Peça ao dono do espaço para cadastrar a chave do Google AI.</p>
      )}
      {administrador && <Chave configurada={data.configurada} />}
    </>
  )
}

function Gerador() {
  const { mutate, data, error, isPending } = useMutation({ mutationFn: () => exigir(api.POST('/api/ia/dicas')) })
  return (
    <>
      <div className="flex flex-col items-start gap-2">
        <Button onClick={() => mutate()} disabled={isPending}>
          <LightbulbIcon />
          {isPending ? 'Analisando…' : data ? 'Gerar de novo' : 'Gerar dicas'}
        </Button>
        <p className="text-sm text-muted-foreground">
          São enviados ao Google totais por mês, saldos e nomes de categorias. Descrições, contas e contatos não são enviados. No plano
          gratuito, o Google pode usar o que recebe para melhorar os produtos dele.
        </p>
      </div>
      {error && <p className="text-destructive">{mensagemDe(error)}</p>}
      {data && !isPending && (
        <>
          <Lista titulo="Para fazer agora" dicas={data.momento} />
          <Lista titulo="Dicas gerais" dicas={data.gerais} />
          <p className="text-sm text-muted-foreground">A IA pode errar. Confira os números antes de decidir.</p>
        </>
      )}
    </>
  )
}

function Lista({ titulo, dicas }: { titulo: string; dicas: Esquemas['Dica'][] }) {
  if (dicas.length === 0) return null
  return (
    <section className="flex flex-col gap-2">
      <h2 className="text-lg font-semibold">{titulo}</h2>
      {dicas.map((dica, indice) => (
        <Card key={indice}>
          <CardContent>
            <h3 className="font-medium">{dica.titulo}</h3>
            <p className="text-sm whitespace-pre-line text-muted-foreground">{dica.texto}</p>
          </CardContent>
        </Card>
      ))}
    </section>
  )
}

function Chave({ configurada }: { configurada: boolean }) {
  const id = useId()
  const cliente = useQueryClient()
  const [chave, setChave] = useState('')
  const atualizar = () => cliente.invalidateQueries({ queryKey: ['ia'] })
  const falhou = (erro: unknown) => toast.error(mensagemDe(erro))
  const guardar = useMutation({
    mutationFn: () => exigir(api.PUT('/api/ia/chave', { body: { chave: chave.trim() } })),
    onSuccess: () => {
      setChave('')
      toast.success('Chave guardada')
      return atualizar()
    },
    onError: falhou,
  })
  const remover = useMutation({
    mutationFn: () => exigir(api.DELETE('/api/ia/chave')),
    onSuccess: atualizar,
    onError: falhou,
  })

  const enviar = (evento: FormEvent) => {
    evento.preventDefault()
    guardar.mutate()
  }

  return (
    <form onSubmit={enviar} className="flex max-w-xl flex-col gap-2 rounded-xl border p-4">
      <Label htmlFor={id}>{configurada ? 'Trocar a chave do Google AI' : 'Chave do Google AI'}</Label>
      <Input
        id={id}
        type="password"
        autoComplete="off"
        required
        minLength={20}
        maxLength={200}
        value={chave}
        onChange={(evento) => setChave(evento.target.value)}
      />
      <p className="text-sm text-muted-foreground">
        Crie a chave em{' '}
        <a className="underline" href="https://aistudio.google.com/apikey" target="_blank" rel="noreferrer">
          aistudio.google.com/apikey
        </a>
        . Ela fica cifrada no servidor e não é mostrada de novo.
      </p>
      <div className="flex flex-wrap gap-2">
        <Button type="submit" variant="outline" disabled={guardar.isPending}>
          Guardar chave
        </Button>
        {configurada && (
          <Button type="button" variant="ghost" onClick={() => remover.mutate()} disabled={remover.isPending}>
            Remover chave
          </Button>
        )}
      </div>
    </form>
  )
}
