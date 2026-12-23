import { lazy, Suspense } from 'react'
import { Link } from 'react-router'
import { Button } from '@/components/ui/button'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { useCadastro } from '@/features/cadastros/recursos'
import type { Lancamento } from '@/features/lancamentos/useLancamentos'

const FormularioLancamento = lazy(async () => ({
  default: (await import('@/features/lancamentos/FormularioLancamento')).FormularioLancamento,
}))

type Propriedades = {
  aberta: boolean
  aoMudar: (aberta: boolean) => void
  lancamento?: Lancamento
  clonar?: boolean
}

export function JanelaLancamento({ aberta, aoMudar, lancamento, clonar }: Propriedades) {
  const editando = lancamento !== undefined && !clonar
  return (
    <JanelaEdicao
      aberta={aberta}
      aoMudar={aoMudar}
      titulo={editando ? 'Editar lançamento' : 'Novo lançamento'}
      descricao="Registre uma receita, despesa ou transferência."
    >
      <Conteudo lancamento={lancamento} clonar={clonar} aoFechar={() => aoMudar(false)} />
    </JanelaEdicao>
  )
}

type PropriedadesConteudo = { lancamento?: Lancamento; clonar?: boolean; aoFechar: () => void }

function Conteudo({ lancamento, clonar, aoFechar }: PropriedadesConteudo) {
  const { data: contas, error, isPending, refetch } = useCadastro('contas')
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  if (contas.every(({ arquivada }) => arquivada)) {
    return (
      <>
        <Vazio titulo="Nenhuma conta ativa" descricao="Cadastre uma conta antes de lançar." />
        <Button asChild onClick={aoFechar}>
          <Link to="/contas">Ir para contas</Link>
        </Button>
      </>
    )
  }

  return (
    <Suspense fallback={<Carregando />}>
      <FormularioLancamento contas={contas} lancamento={lancamento} clonar={clonar} aoSalvar={aoFechar} />
    </Suspense>
  )
}
