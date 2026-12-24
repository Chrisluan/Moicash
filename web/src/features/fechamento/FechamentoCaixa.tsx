import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { LockIcon } from 'lucide-react'
import { useId, useState } from 'react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Field, FieldDescription, FieldGroup, FieldLabel } from '@/components/ui/field'
import { Input } from '@/components/ui/input'
import { AvisoErro } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { usePerfil } from '@/features/conta/usePerfil'
import { administra } from '@/features/membros/papeis'
import { api, exigir } from '@/lib/api'
import { formatarData, hojeIso } from '@/lib/formatos'

export function FechamentoCaixa() {
  const [aberta, setAberta] = useState(false)
  const { data: perfil } = usePerfil()
  const { data } = useQuery({
    queryKey: ['fechamento'],
    queryFn: ({ signal }) => exigir(api.GET('/api/fechamento', { signal })),
  })
  if (!data) return null
  const administrador = administra(perfil?.espacoAtual?.papel)
  if (!data.ate && !administrador) return null

  return (
    <div className="flex flex-wrap items-center justify-between gap-2 rounded-xl border p-4 text-sm">
      <p className="flex items-center gap-2 text-muted-foreground">
        <LockIcon className="size-4 shrink-0" />
        {data.ate ? `Caixa fechado até ${formatarData(data.ate)}` : 'Caixa aberto: todos os lançamentos podem ser alterados'}
      </p>
      {administrador && (
        <Button variant="outline" size="sm" onClick={() => setAberta(true)}>
          {data.ate ? 'Mudar fechamento' : 'Fechar caixa'}
        </Button>
      )}
      <JanelaEdicao
        aberta={aberta}
        aoMudar={setAberta}
        titulo="Fechamento de caixa"
        descricao="Até a data escolhida, ninguém cria, edita ou exclui lançamentos, nem por importação ou pelo celular."
      >
        <Formulario atual={data.ate} aoSalvar={() => setAberta(false)} />
      </JanelaEdicao>
    </div>
  )
}

function Formulario({ atual, aoSalvar }: { atual: string | null; aoSalvar: () => void }) {
  const id = useId()
  const [ate, setAte] = useState(atual ?? '')
  const consultas = useQueryClient()
  const { mutate, error, isPending } = useMutation({
    mutationFn: (nova: string | null) => exigir(api.PUT('/api/fechamento', { body: { ate: nova } })),
    onSuccess: async (salvo) => {
      consultas.setQueryData(['fechamento'], salvo)
      toast.success(salvo.ate ? `Caixa fechado até ${formatarData(salvo.ate)}` : 'Caixa reaberto')
      aoSalvar()
      await consultas.invalidateQueries({ queryKey: ['fechamento'] })
    },
  })

  return (
    <form
      onSubmit={(evento) => {
        evento.preventDefault()
        mutate(ate)
      }}
    >
      <FieldGroup>
        <Field>
          <FieldLabel htmlFor={id}>Fechar até</FieldLabel>
          <Input id={id} type="date" max={hojeIso()} value={ate} onChange={({ target }) => setAte(target.value)} />
          <FieldDescription>Um lançamento pendente desse período ainda pode ser confirmado com data posterior.</FieldDescription>
        </Field>
        <AvisoErro erro={error} />
        <Button type="submit" disabled={!ate || isPending}>
          Fechar caixa
        </Button>
        {atual && (
          <Button type="button" variant="outline" disabled={isPending} onClick={() => mutate(null)}>
            Reabrir tudo
          </Button>
        )}
      </FieldGroup>
    </form>
  )
}
