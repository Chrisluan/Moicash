import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { type FormEvent, useId, useState } from 'react'
import { Button } from '@/components/ui/button'
import { Field, FieldGroup, FieldLabel } from '@/components/ui/field'
import { Input } from '@/components/ui/input'
import { AvisoErro, Carregando, Falha } from '@/componentes/Estados'
import { Exportar } from '@/componentes/Exportar'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { type Opcao, Seletor } from '@/componentes/Seletor'
import { usePodeEditar } from '@/features/conta/useAcesso'
import type { Intervalo } from '@/features/negocio/PaginaNegocio'
import { api, type Esquemas, exigir } from '@/lib/api'

type Categoria = Esquemas['CategoriaClassificada']
type Conta = Esquemas['ContaClassificada']
type Grupo = NonNullable<Esquemas['GrupoDre']>
type Atividade = NonNullable<Esquemas['AtividadeCaixa']>

const grupos: Record<Grupo, string> = {
  receitaBruta: 'Receita bruta',
  deducoesReceita: 'Deduções da receita',
  custos: 'Custos',
  despesasOperacionais: 'Despesas operacionais',
  receitasFinanceiras: 'Receitas financeiras',
  despesasFinanceiras: 'Despesas financeiras',
  tributosLucro: 'Tributos sobre o lucro',
  foraDoResultado: 'Fora do resultado',
}
const atividades: Record<Atividade, string> = {
  operacional: 'Operacional',
  investimento: 'Investimento',
  financiamento: 'Financiamento',
}
const gruposDe: Record<Categoria['tipo'], Grupo[]> = {
  receita: ['receitaBruta', 'receitasFinanceiras', 'foraDoResultado'],
  despesa: ['deducoesReceita', 'custos', 'despesasOperacionais', 'despesasFinanceiras', 'tributosLucro', 'foraDoResultado'],
}
const opcoesAtividade: Opcao[] = Object.entries(atividades).map(([valor, rotulo]) => ({ valor, rotulo }))

export function VisaoContabil({ de, ate }: Intervalo) {
  const [aberta, setAberta] = useState<Categoria | Conta>()
  const podeEditar = usePodeEditar('cadastros')
  const { data, error, isPending, refetch } = useQuery({
    queryKey: ['relatorio', 'classificacao'],
    queryFn: ({ signal }) => exigir(api.GET('/api/negocio/classificacao', { signal })),
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const fechar = () => setAberta(undefined)

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="text-lg font-medium">De-para do plano de contas</h2>
        <Exportar
          nome={`lancamentos-contabeis-${ate.slice(0, 7)}`}
          buscar={(formato) => exigir(api.GET('/api/negocio/contabil/exportar', { params: { query: { de, ate, formato } }, parseAs: 'blob' }))}
        />
      </div>
      <p className="text-sm text-muted-foreground">
        O arquivo traz data, conta de débito, conta de crédito, valor e histórico dos lançamentos confirmados. Combine os códigos com quem faz sua
        contabilidade.
      </p>
      <Secao titulo="Categorias">
        {data.categorias.map((categoria) => (
          <Linha
            key={categoria.id}
            nome={categoria.nome}
            codigo={categoria.codigoContabil}
            detalhe={[
              categoria.grupoDre ? grupos[categoria.grupoDre] : 'Grupo automático',
              categoria.atividade && atividades[categoria.atividade],
            ]
              .filter(Boolean)
              .join(' · ')}
            aoEditar={podeEditar ? () => setAberta(categoria) : undefined}
          />
        ))}
      </Secao>
      <Secao titulo="Contas">
        {data.contas.map((conta) => (
          <Linha key={conta.id} nome={conta.nome} codigo={conta.codigoContabil} aoEditar={podeEditar ? () => setAberta(conta) : undefined} />
        ))}
      </Secao>
      <JanelaEdicao aberta={aberta !== undefined} aoMudar={fechar} titulo={aberta?.nome ?? ''} descricao="Como aparece na DRE, no fluxo e na contabilidade.">
        {aberta && <Formulario atual={aberta} aoSalvar={fechar} />}
      </JanelaEdicao>
    </>
  )
}

function Secao({ titulo, children }: { titulo: string; children: React.ReactNode[] }) {
  return (
    <section className="flex flex-col gap-2">
      <h3 className="font-medium">{titulo}</h3>
      {children.length > 0 ? <ul className="divide-y rounded-xl border">{children}</ul> : <p className="text-sm text-muted-foreground">Nada cadastrado.</p>}
    </section>
  )
}

function Linha({ nome, codigo, detalhe, aoEditar }: { nome: string; codigo: string | null; detalhe?: string; aoEditar?: () => void }) {
  return (
    <li className="flex items-center gap-3 p-3 pl-4">
      <div className="min-w-0 flex-1">
        <p className="truncate font-medium">{nome}</p>
        {detalhe && <p className="truncate text-sm text-muted-foreground">{detalhe}</p>}
      </div>
      <span className="text-sm tabular-nums">{codigo ?? 'Sem código'}</span>
      {aoEditar && (
        <Button variant="outline" size="sm" aria-label={`Classificar ${nome}`} onClick={aoEditar}>
          Editar
        </Button>
      )}
    </li>
  )
}

function Formulario({ atual, aoSalvar }: { atual: Categoria | Conta; aoSalvar: () => void }) {
  const id = useId()
  const categoria = 'paiId' in atual ? atual : undefined
  const [codigo, setCodigo] = useState(atual.codigoContabil ?? '')
  const [grupo, setGrupo] = useState<string>(categoria?.grupoDre ?? '')
  const [atividade, setAtividade] = useState<string>(categoria?.atividade ?? '')
  const consultas = useQueryClient()
  const { mutate, error, isPending } = useMutation({
    mutationFn: () => {
      const params = { path: { id: atual.id } }
      const codigoContabil = codigo.trim() || null
      return categoria
        ? exigir(
            api.PUT('/api/negocio/categorias/{id}', {
              params,
              body: { codigoContabil, grupoDre: (grupo || null) as Grupo | null, atividade: (atividade || null) as Atividade | null },
            }),
          )
        : exigir(api.PUT('/api/negocio/contas/{id}', { params, body: { codigoContabil } }))
    },
    onSuccess: async () => {
      aoSalvar()
      await Promise.all(['relatorio', 'cadastro'].map((chave) => consultas.invalidateQueries({ queryKey: [chave] })))
    },
  })
  const enviar = (evento: FormEvent) => {
    evento.preventDefault()
    mutate()
  }

  return (
    <form onSubmit={enviar}>
      <FieldGroup>
        {categoria && (
          <>
            <Field>
              <FieldLabel htmlFor={`${id}-grupo`}>Grupo na DRE</FieldLabel>
              <Seletor
                id={`${id}-grupo`}
                valor={grupo}
                aoMudar={setGrupo}
                opcoes={gruposDe[categoria.tipo].map((valor) => ({ valor, rotulo: grupos[valor] }))}
                vazio="O mesmo da categoria acima"
              />
            </Field>
            <Field>
              <FieldLabel htmlFor={`${id}-atividade`}>Atividade no fluxo de caixa</FieldLabel>
              <Seletor id={`${id}-atividade`} valor={atividade} aoMudar={setAtividade} opcoes={opcoesAtividade} vazio="A mesma da categoria acima" />
            </Field>
          </>
        )}
        <Field>
          <FieldLabel htmlFor={`${id}-codigo`}>Conta contábil</FieldLabel>
          <Input id={`${id}-codigo`} maxLength={30} autoComplete="off" value={codigo} onChange={({ target }) => setCodigo(target.value)} />
        </Field>
        <AvisoErro erro={error} />
        <Button type="submit" disabled={isPending}>
          Salvar
        </Button>
      </FieldGroup>
    </form>
  )
}
