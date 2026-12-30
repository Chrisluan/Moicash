import { useMutation, useQuery } from '@tanstack/react-query'
import { useId, useState } from 'react'
import { useNavigate, useParams } from 'react-router'
import { toast } from 'sonner'
import { Dinheiro } from '@/componentes/Dinheiro'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Field, FieldLabel } from '@/components/ui/field'
import { Input } from '@/components/ui/input'
import { EntradaValor } from '@/componentes/CampoValor'
import { AvisoErro, Carregando, Falha, Vazio } from '@/componentes/Estados'
import { useCadastro, useInvalidarFinancas } from '@/features/cadastros/recursos'
import { usePodeEditar } from '@/features/conta/useAcesso'
import { PaginaNaoEncontrada } from '@/layout/PaginaNaoEncontrada'
import { api, exigir } from '@/lib/api'
import { formatarComSinal, formatarData, formatarMoeda, hojeIso } from '@/lib/formatos'

export function PaginaConciliar() {
  const { id = '' } = useParams()
  const campo = useId()
  const [ate, setAte] = useState(hojeIso)
  const { data: contas, error, isPending, refetch } = useCadastro('contas')
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const conta = contas.find((c) => c.id === id)
  if (!conta) return <PaginaNaoEncontrada />

  return (
    <>
      <h1 className="text-2xl font-semibold tracking-tight">Conciliar {conta.nome}</h1>
      <p className="text-sm text-muted-foreground">
        Informe a data e o saldo do extrato do banco e marque o que aparece nele. Quando a diferença zerar, a conta confere.
      </p>
      <Field className="max-w-xs">
        <FieldLabel htmlFor={campo}>Data do extrato</FieldLabel>
        <Input id={campo} type="date" value={ate} onChange={({ target }) => target.value && setAte(target.value)} />
      </Field>
      <Abertos key={ate} contaId={id} moeda={conta.moeda} ate={ate} />
    </>
  )
}

function Abertos({ contaId, moeda, ate }: { contaId: string; moeda: string; ate: string }) {
  const id = useId()
  const navegar = useNavigate()
  const invalidar = useInvalidarFinancas()
  const podeEditar = usePodeEditar('lancamentos')
  const [saldo, setSaldo] = useState(0)
  const [marcados, setMarcados] = useState<ReadonlySet<string>>(new Set())
  const params = { path: { id: contaId } }
  const { data, error, isPending, refetch } = useQuery({
    queryKey: ['extrato', 'conciliacao', contaId, ate],
    queryFn: ({ signal }) => exigir(api.GET('/api/contas/{id}/conciliacao', { signal, params: { ...params, query: { ate } } })),
  })
  const conciliar = useMutation({
    mutationFn: (alvos: { id: string; rev: number }[]) => exigir(api.POST('/api/contas/{id}/conciliacao', { params, body: { alvos } })),
    onSuccess: async () => {
      toast.success('Lançamentos conciliados')
      await invalidar()
      await navegar(`/contas/${contaId}`)
    },
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />

  const escolhidos = data.itens.filter(({ lancamentoId }) => marcados.has(lancamentoId))
  const conferido = data.saldoConciliadoCentavos + escolhidos.reduce((soma, { valorCentavos }) => soma + valorCentavos, 0)
  const diferenca = saldo - conferido
  const alternar = (lancamentoId: string) =>
    setMarcados((atuais) => new Set(atuais.has(lancamentoId) ? [...atuais].filter((outro) => outro !== lancamentoId) : [...atuais, lancamentoId]))

  return (
    <>
      <div className="grid gap-4 rounded-xl border p-4 sm:grid-cols-3">
        <Field>
          <FieldLabel htmlFor={id}>Saldo do extrato</FieldLabel>
          <EntradaValor id={id} valor={saldo} aoMudar={setSaldo} moeda={moeda} aceitaNegativo />
        </Field>
        <Numero rotulo="Saldo conferido" valor={formatarMoeda(conferido, moeda)} />
        <Numero rotulo="Diferença" valor={diferenca === 0 ? 'Confere' : formatarComSinal(diferenca, moeda)} />
      </div>
      {data.itens.length === 0 ? (
        <Vazio titulo="Nada a conciliar" descricao="Todos os lançamentos confirmados até esta data já foram conciliados." />
      ) : (
        <>
          <div className="flex items-center justify-between gap-2 text-sm">
            <span>
              {escolhidos.length} de {data.itens.length} marcados
            </span>
            <Button
              variant="ghost"
              size="sm"
              onClick={() => setMarcados(new Set(escolhidos.length === data.itens.length ? [] : data.itens.map((item) => item.lancamentoId)))}
            >
              {escolhidos.length === data.itens.length ? 'Desmarcar todos' : 'Marcar todos'}
            </Button>
          </div>
          <ul className="divide-y rounded-xl border">
            {data.itens.map(({ lancamentoId, descricao, data: dia, valorCentavos }) => (
              <li key={lancamentoId}>
                <label className="flex items-center gap-3 p-3 pl-4">
                  <Checkbox checked={marcados.has(lancamentoId)} onCheckedChange={() => alternar(lancamentoId)} aria-label={descricao} />
                  <span className="min-w-0 flex-1">
                    <span className="block truncate font-medium">{descricao}</span>
                    <span className="text-sm text-muted-foreground">{formatarData(dia)}</span>
                  </span>
                  <span className="font-medium tabular-nums">
                    <Dinheiro centavos={valorCentavos} moeda={moeda} comSinal />
                  </span>
                </label>
              </li>
            ))}
          </ul>
        </>
      )}
      {data.temMais && <p className="text-sm text-muted-foreground">Há mais lançamentos. Concilie estes para ver os próximos.</p>}
      <AvisoErro erro={conciliar.error} />
      {podeEditar && data.itens.length > 0 && (
        <Button
          className="self-start"
          disabled={escolhidos.length === 0 || conciliar.isPending}
          onClick={() => conciliar.mutate(escolhidos.map(({ lancamentoId, rev }) => ({ id: lancamentoId, rev })))}
        >
          Conciliar {escolhidos.length}
        </Button>
      )}
    </>
  )
}

function Numero({ rotulo, valor }: { rotulo: string; valor: string }) {
  return (
    <div>
      <p className="text-sm text-muted-foreground">{rotulo}</p>
      <p className="text-lg font-semibold tabular-nums">{valor}</p>
    </div>
  )
}
