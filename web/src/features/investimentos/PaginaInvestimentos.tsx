import { Navigate, NavLink, useLocation, useParams } from 'react-router'
import { Button } from '@/components/ui/button'
import { VisaoCarteira } from '@/features/investimentos/VisaoCarteira'
import { VisaoDesempenho } from '@/features/investimentos/VisaoDesempenho'
import { VisaoImposto } from '@/features/investimentos/VisaoImposto'
import { VisaoOperacoes } from '@/features/investimentos/VisaoOperacoes'
import { PaginaNaoEncontrada } from '@/layout/PaginaNaoEncontrada'

const visoes = {
  carteira: { titulo: 'Carteira', Visao: VisaoCarteira },
  operacoes: { titulo: 'Operações', Visao: VisaoOperacoes },
  desempenho: { titulo: 'Desempenho', Visao: VisaoDesempenho },
  imposto: { titulo: 'Imposto de renda', Visao: VisaoImposto },
}

export function PaginaInvestimentos() {
  const { search } = useLocation()
  const { visao } = useParams()
  if (!visao) return <Navigate to="/investimentos/carteira" replace />
  if (!Object.hasOwn(visoes, visao)) return <PaginaNaoEncontrada />
  const { Visao } = visoes[visao as keyof typeof visoes]

  return (
    <>
      <h1 className="text-2xl font-semibold tracking-tight">Investimentos</h1>
      <nav aria-label="Investimentos" className="-mx-4 no-scrollbar flex gap-1 overflow-x-auto px-4 print:hidden">
        {Object.entries(visoes).map(([caminho, { titulo }]) => (
          <Button key={caminho} asChild size="sm" variant={caminho === visao ? 'secondary' : 'ghost'}>
            <NavLink to={`/investimentos/${caminho}${search}`}>{titulo}</NavLink>
          </Button>
        ))}
      </nav>
      <Visao />
    </>
  )
}
