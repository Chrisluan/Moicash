import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ChevronLeftIcon, ChevronRightIcon } from 'lucide-react'
import { useId, useState } from 'react'
import { Link } from 'react-router'
import { toast } from 'sonner'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { useFiltros } from '@/componentes/useFiltros'
import { usePodeEditar } from '@/features/conta/useAcesso'
import { TabelaRelatorio } from '@/features/relatorios/TabelaRelatorio'
import { api, type Esquemas, exigir, mensagemDe } from '@/lib/api'
import { formatarMes, formatarMoeda, hojeIso } from '@/lib/formatos'

export function PaginaCarneLeao() {
  const { ler, mudar } = useFiltros()
  const ano = Number(ler('ano')) || Number(hojeIso().slice(0, 4))
  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold tracking-tight">Carnê-leão</h1>
        <div className="flex items-center gap-1">
          <Button variant="outline" size="icon" aria-label="Ano anterior" onClick={() => mudar('ano', String(ano - 1))}>
            <ChevronLeftIcon />
          </Button>
          <span aria-live="polite" className="min-w-16 text-center font-medium tabular-nums">
            {ano}
          </span>
          <Button variant="outline" size="icon" aria-label="Próximo ano" onClick={() => mudar('ano', String(ano + 1))}>
            <ChevronRightIcon />
          </Button>
        </div>
      </div>
      <Apuracao ano={ano} />
    </>
  )
}

function Apuracao({ ano }: { ano: number }) {
  const { data, error, isPending, refetch } = useQuery({
    queryKey: ['relatorios', 'carne-leao', ano],
    queryFn: ({ signal }) => exigir(api.GET('/api/carne-leao/{ano}', { signal, params: { path: { ano } } })),
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  if (data.semCategorias) {
    return (
      <>
        <Vazio
          titulo="Nenhuma categoria classificada"
          descricao="Em Cadastros, edite as categorias dos rendimentos recebidos de pessoas físicas ou do exterior e das despesas dedutíveis e escolha o uso no carnê-leão."
        />
        <Button asChild className="self-center">
          <Link to="/cadastros/categorias">Ir para categorias</Link>
        </Button>
      </>
    )
  }

  const semTabela = data.meses.some(({ impostoCentavos }) => impostoCentavos === null)
  const total = (ler: (mes: Esquemas['MesCarneLeao']) => number) => formatarMoeda(data.meses.reduce((soma, mes) => soma + ler(mes), 0))
  return (
    <>
      <p className="text-sm text-muted-foreground">
        Considera os lançamentos confirmados pela data do pagamento. O DARF, código {data.codigoReceita}, vence no último dia útil do mês
        seguinte. É uma estimativa para conferência: o cálculo oficial e o DARF saem do Carnê-Leão Web, da Receita Federal.
      </p>
      <Dependentes key={`${ano}-${data.dependentes}`} ano={ano} atual={data.dependentes} />
      {semTabela && (
        <Alert>
          <AlertDescription>
            A tabela do imposto deste ano ainda não está no sistema. Os rendimentos e as despesas aparecem, sem o imposto.
          </AlertDescription>
        </Alert>
      )}
      <TabelaRelatorio
        colunas={['Mês', 'Rendimentos', 'Livro-caixa', 'Deduções', 'Base', 'Imposto']}
        linhas={data.meses.map((mes) => ({
          id: mes.mes,
          titulo: formatarMes(mes.mes.slice(0, 7)).replace(/^./, (letra) => letra.toUpperCase()),
          detalhe: detalhe(mes),
          valores: [
            formatarMoeda(mes.rendimentosCentavos),
            formatarMoeda(mes.livroCaixaCentavos),
            formatarMoeda(mes.deducoesCentavos),
            formatarMoeda(mes.baseCentavos),
            mes.impostoCentavos === null ? '—' : formatarMoeda(mes.impostoCentavos),
          ],
        }))}
        total={[
          total((mes) => mes.rendimentosCentavos),
          total((mes) => mes.livroCaixaCentavos),
          total((mes) => mes.deducoesCentavos),
          total((mes) => mes.baseCentavos),
          semTabela ? '—' : total((mes) => mes.impostoCentavos ?? 0),
        ]}
      />
    </>
  )
}

function detalhe({ rendimentosCentavos, simplificado, livroCaixaASomarCentavos }: Esquemas['MesCarneLeao']) {
  return [
    rendimentosCentavos > 0 && (simplificado ? 'Desconto simplificado' : 'Deduções detalhadas'),
    livroCaixaASomarCentavos > 0 && `${formatarMoeda(livroCaixaASomarCentavos)} de livro-caixa a somar no próximo mês`,
  ]
    .filter(Boolean)
    .join(' · ')
}

function Dependentes({ ano, atual }: { ano: number; atual: number }) {
  const id = useId()
  const [valor, setValor] = useState(String(atual))
  const podeEditar = usePodeEditar('relatorios')
  const consultas = useQueryClient()
  const { mutate, isPending } = useMutation({
    mutationFn: (dependentes: number) =>
      exigir(api.PUT('/api/carne-leao/{ano}', { params: { path: { ano } }, body: { dependentes } })),
    onSuccess: (apuracao) => {
      consultas.setQueryData(['relatorios', 'carne-leao', ano], apuracao)
      toast.success('Dependentes atualizados')
    },
    onError: (erro) => toast.error(mensagemDe(erro)),
  })

  return (
    <form
      className="flex items-end gap-2"
      onSubmit={(evento) => {
        evento.preventDefault()
        mutate(Number(valor))
      }}
    >
      <div className="flex w-32 flex-col gap-1.5">
        <Label htmlFor={id}>Dependentes</Label>
        <Input id={id} type="number" min={0} max={20} required disabled={!podeEditar} value={valor} onChange={({ target }) => setValor(target.value)} />
      </div>
      {podeEditar && (
        <Button type="submit" variant="outline" disabled={isPending || Number(valor) === atual}>
          Salvar
        </Button>
      )}
    </form>
  )
}
