import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Trash2Icon } from 'lucide-react'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { toast } from 'sonner'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoOpcoes } from '@/componentes/CampoOpcoes'
import { CampoTexto } from '@/componentes/CampoTexto'
import { AvisoErro, Carregando, Falha } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { usePodeEditar } from '@/features/conta/useAcesso'
import { api, exigir, mensagemDe } from '@/lib/api'
import { formatarData, hojeIso } from '@/lib/formatos'

const esquema = z.object({
  moeda: z.string().min(1, 'Escolha a moeda'),
  data: z.string().min(1, 'Informe a data'),
  valor: z.string().regex(/^\d{1,7}([.,]\d{1,10})?$/, 'Informe quantos reais vale uma unidade, como 5,43'),
})

type Dados = z.infer<typeof esquema>

export function Cotacoes({ moedas }: { moedas: string[] }) {
  const [aberta, setAberta] = useState(false)
  return (
    <>
      <Button variant="outline" size="sm" onClick={() => setAberta(true)}>
        Cotações
      </Button>
      <JanelaEdicao
        aberta={aberta}
        aoMudar={setAberta}
        titulo="Cotações"
        descricao="O total em reais usa a cotação mais recente de cada moeda até a data do saldo."
      >
        <Conteudo moedas={moedas} />
      </JanelaEdicao>
    </>
  )
}

function useAtualizar() {
  const consultas = useQueryClient()
  return () =>
    Promise.all([
      consultas.invalidateQueries({ queryKey: ['cambios'] }),
      consultas.invalidateQueries({ queryKey: ['saldos'] }),
    ])
}

function Conteudo({ moedas }: { moedas: string[] }) {
  const podeEditar = usePodeEditar('cadastros')
  const atualizar = useAtualizar()
  const { data, error, isPending, refetch } = useQuery({
    queryKey: ['cambios'],
    queryFn: ({ signal }) => exigir(api.GET('/api/cambios', { signal })),
  })
  const { mutate: excluir } = useMutation({
    mutationFn: (id: string) => exigir(api.DELETE('/api/cambios/{id}', { params: { path: { id } } })),
    onSuccess: atualizar,
    onError: (erro) => toast.error(mensagemDe(erro)),
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />

  return (
    <div className="flex flex-col gap-4">
      {podeEditar && <Formulario moedas={moedas} aoSalvar={atualizar} />}
      {data.length > 0 && (
        <ul className="max-h-60 divide-y overflow-y-auto rounded-xl border text-sm">
          {data.map(({ id, moeda, data: dia, valor }) => (
            <li key={id} className="flex items-center gap-2 p-2 pl-3">
              <span className="flex-1 tabular-nums">
                1 {moeda} = R$ {valor.replace('.', ',')}
                <span className="block text-muted-foreground">{formatarData(dia)}</span>
              </span>
              {podeEditar && (
                <Button variant="ghost" size="icon" aria-label={`Excluir cotação de ${moeda} em ${formatarData(dia)}`} onClick={() => excluir(id)}>
                  <Trash2Icon />
                </Button>
              )}
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}

function Formulario({ moedas, aoSalvar }: { moedas: string[]; aoSalvar: () => Promise<unknown> }) {
  const { control, handleSubmit, reset } = useForm<Dados>({
    resolver: zodResolver(esquema),
    defaultValues: { moeda: moedas[0] ?? '', data: hojeIso(), valor: '' },
  })
  const { mutate, error, isPending } = useMutation({
    mutationFn: ({ valor, ...dados }: Dados) =>
      exigir(api.PUT('/api/cambios', { body: { ...dados, valor: valor.replace(',', '.') } })),
    onSuccess: async (_, { moeda, data }) => {
      reset({ moeda, data, valor: '' })
      toast.success('Cotação salva')
      await aoSalvar()
    },
  })

  return (
    <form noValidate onSubmit={handleSubmit((dados) => mutate(dados))}>
      <FieldGroup>
        <div className="grid grid-cols-2 gap-4">
          <CampoOpcoes controle={control} nome="moeda" rotulo="Moeda" opcoes={moedas.map((moeda) => ({ valor: moeda, rotulo: moeda }))} />
          <CampoTexto controle={control} nome="data" rotulo="Data" type="date" />
        </div>
        <CampoTexto controle={control} nome="valor" rotulo="Valor em reais" inputMode="decimal" autoComplete="off" />
        <AvisoErro erro={error} />
        <Button type="submit" disabled={isPending}>
          Salvar cotação
        </Button>
      </FieldGroup>
    </form>
  )
}
