import { useId } from 'react'
import { Navigate, NavLink, useLocation, useParams } from 'react-router'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Vazio } from '@/componentes/Estados'
import { useFiltros } from '@/componentes/useFiltros'
import { VisaoCenarios } from '@/features/negocio/VisaoCenarios'
import { VisaoContabil } from '@/features/negocio/VisaoContabil'
import { VisaoDfc } from '@/features/negocio/VisaoDfc'
import { VisaoDre } from '@/features/negocio/VisaoDre'
import { VisaoIndicadores } from '@/features/negocio/VisaoIndicadores'
import { PaginaNaoEncontrada } from '@/layout/PaginaNaoEncontrada'
import { hojeIso, limitesDoMes } from '@/lib/formatos'

export type Intervalo = { de: string; ate: string }

const visoes = {
  indicadores: { titulo: 'Indicadores', Visao: VisaoIndicadores },
  dre: { titulo: 'DRE', Visao: VisaoDre },
  caixa: { titulo: 'Fluxo por atividade', Visao: VisaoDfc },
  cenarios: { titulo: 'Cenários', Visao: undefined },
  contabil: { titulo: 'Contabilidade', Visao: VisaoContabil },
}

export function PaginaNegocio() {
  const id = useId()
  const { search } = useLocation()
  const { visao } = useParams()
  const { ler, mudar } = useFiltros()
  if (!visao) return <Navigate to={`/negocio/indicadores${search}`} replace />
  if (!Object.hasOwn(visoes, visao)) return <PaginaNaoEncontrada />

  const { Visao } = visoes[visao as keyof typeof visoes]
  const atual = hojeIso().slice(0, 7)
  const inicio = ler('inicio') || `${atual.slice(0, 4)}-01`
  const fim = ler('fim') || atual
  const intervalo = { de: limitesDoMes(inicio).de, ate: limitesDoMes(fim).ate }

  return (
    <>
      <h1 className="text-2xl font-semibold tracking-tight">Negócio</h1>
      <nav aria-label="Negócio" className="-mx-4 no-scrollbar flex gap-1 overflow-x-auto px-4 print:hidden">
        {Object.entries(visoes).map(([caminho, { titulo }]) => (
          <Button key={caminho} asChild size="sm" variant={caminho === visao ? 'secondary' : 'ghost'}>
            <NavLink to={`/negocio/${caminho}${search}`}>{titulo}</NavLink>
          </Button>
        ))}
      </nav>
      {Visao ? (
        <>
          <div className="grid grid-cols-2 gap-2 sm:max-w-md">
            <div className="flex min-w-0 flex-col gap-1.5">
              <Label htmlFor={`${id}-inicio`}>Do mês</Label>
              <Input id={`${id}-inicio`} type="month" value={inicio} onChange={({ target }) => mudar('inicio', target.value)} />
            </div>
            <div className="flex min-w-0 flex-col gap-1.5">
              <Label htmlFor={`${id}-fim`}>Até o mês</Label>
              <Input id={`${id}-fim`} type="month" value={fim} onChange={({ target }) => mudar('fim', target.value)} />
            </div>
          </div>
          {inicio > fim ? (
            <Vazio titulo="Período inválido" descricao="O primeiro mês precisa ser anterior ao último." />
          ) : (
            <Visao {...intervalo} />
          )}
        </>
      ) : (
        <VisaoCenarios />
      )}
    </>
  )
}
