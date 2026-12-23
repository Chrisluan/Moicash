import { useId } from 'react'
import { Navigate, NavLink, useLocation, useParams } from 'react-router'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Switch } from '@/components/ui/switch'
import { Vazio } from '@/componentes/Estados'
import { Exportar } from '@/componentes/Exportar'
import { Seletor } from '@/componentes/Seletor'
import { useFiltros } from '@/componentes/useFiltros'
import { VisaoMetas } from '@/features/metas/VisaoMetas'
import { type Consulta, useMoedas } from '@/features/relatorios/useRelatorios'
import { VisaoBalanco } from '@/features/relatorios/VisaoBalanco'
import { VisaoFluxo } from '@/features/relatorios/VisaoFluxo'
import { VisaoPendencias } from '@/features/relatorios/VisaoPendencias'
import { VisaoResumo } from '@/features/relatorios/VisoesResumo'
import { PaginaNaoEncontrada } from '@/layout/PaginaNaoEncontrada'
import { api, exigir } from '@/lib/api'
import { deslocarMes, formatarData, hojeIso, limitesDoMes } from '@/lib/formatos'

type Filtro = 'inicio' | 'grupo' | 'moeda'

const relatorios: Record<string, { titulo: string; meses: [number, number]; filtros: Filtro[] }> = {
  totais: { titulo: 'Totais', meses: [0, 0], filtros: ['inicio', 'grupo', 'moeda'] },
  evolucao: { titulo: 'Evolução', meses: [-5, 0], filtros: ['inicio', 'grupo', 'moeda'] },
  fluxo: { titulo: 'Fluxo de caixa', meses: [-2, 3], filtros: ['inicio', 'moeda'] },
  pendencias: { titulo: 'A pagar e receber', meses: [0, 0], filtros: ['moeda'] },
  balanco: { titulo: 'Balanço', meses: [0, 0], filtros: ['moeda'] },
  metas: { titulo: 'Planejado x realizado', meses: [0, 0], filtros: ['inicio'] },
}

const opcoesAgrupar = [
  { valor: 'categoria', rotulo: 'Por categoria' },
  { valor: 'centro', rotulo: 'Por centro' },
  { valor: 'projeto', rotulo: 'Por projeto' },
  { valor: 'contato', rotulo: 'Por contato' },
  { valor: 'tag', rotulo: 'Por tag' },
  { valor: 'conta', rotulo: 'Por conta' },
]

const opcoesRegime = [
  { valor: 'competencia', rotulo: 'Por competência' },
  { valor: 'caixa', rotulo: 'Por caixa' },
]

export function PaginaRelatorios() {
  const id = useId()
  const { search } = useLocation()
  const { relatorio } = useParams()
  const { ler, mudar } = useFiltros()
  const { moedas, principal } = useMoedas()
  if (!relatorio) return <Navigate to={`/relatorios/totais${search}`} replace />
  if (!Object.hasOwn(relatorios, relatorio)) return <PaginaNaoEncontrada />

  const { titulo, meses, filtros } = relatorios[relatorio]
  const atual = hojeIso().slice(0, 7)
  const ate = ler('ate') || limitesDoMes(deslocarMes(atual, meses[1])).ate
  const de = filtros.includes('inicio') ? ler('de') || limitesDoMes(deslocarMes(atual, meses[0])).de : ate
  const consulta: Consulta = {
    De: de,
    Ate: ate,
    Moeda: ler('moeda') || principal,
    Regime: ler('regime') || 'competencia',
    Agrupar: ler('agrupar') || 'categoria',
    SomenteConfirmados: ler('confirmados') === 'sim',
  }

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold tracking-tight">Relatórios</h1>
        <Exportar
          nome={`${relatorio}-${ate}`}
          buscar={(formato) =>
            exigir(
              api.GET('/api/relatorios/exportar/{relatorio}', {
                params: { path: { relatorio }, query: { ...consulta, formato } },
                parseAs: 'blob',
              }),
            )
          }
        />
      </div>
      <nav aria-label="Relatórios" className="-mx-4 no-scrollbar flex gap-1 overflow-x-auto px-4 print:hidden">
        {Object.entries(relatorios).map(([caminho, { titulo: nome }]) => (
          <Button key={caminho} asChild size="sm" variant={caminho === relatorio ? 'secondary' : 'ghost'}>
            <NavLink to={`/relatorios/${caminho}${search}`}>{nome}</NavLink>
          </Button>
        ))}
      </nav>
      <div className="grid grid-cols-2 items-end gap-2 lg:grid-cols-6 print:hidden">
        {filtros.includes('inicio') && (
          <div className="flex min-w-0 flex-col gap-1.5">
            <Label htmlFor={`${id}-de`}>De</Label>
            <Input id={`${id}-de`} type="date" value={de} onChange={({ target }) => mudar('de', target.value)} />
          </div>
        )}
        <div className="flex min-w-0 flex-col gap-1.5">
          <Label htmlFor={`${id}-ate`}>{filtros.includes('inicio') ? 'Até' : 'Data'}</Label>
          <Input id={`${id}-ate`} type="date" value={ate} onChange={({ target }) => mudar('ate', target.value)} />
        </div>
        {filtros.includes('grupo') && (
          <>
            <Seletor rotulo="Agrupar" valor={consulta.Agrupar ?? ''} aoMudar={(v) => mudar('agrupar', v)} opcoes={opcoesAgrupar} />
            <Seletor rotulo="Regime" valor={consulta.Regime ?? ''} aoMudar={(v) => mudar('regime', v)} opcoes={opcoesRegime} />
            <div className="flex h-9 items-center gap-2">
              <Switch
                id={`${id}-confirmados`}
                checked={consulta.SomenteConfirmados}
                onCheckedChange={(ligado) => mudar('confirmados', ligado ? 'sim' : '')}
              />
              <Label htmlFor={`${id}-confirmados`}>Só confirmados</Label>
            </div>
          </>
        )}
        {filtros.includes('moeda') && moedas.length > 1 && (
          <Seletor
            rotulo="Moeda"
            valor={consulta.Moeda ?? ''}
            aoMudar={(v) => mudar('moeda', v)}
            opcoes={moedas.map((moeda) => ({ valor: moeda, rotulo: moeda }))}
          />
        )}
      </div>
      <h2 className="text-lg font-medium">
        {titulo}
        <span className="block text-sm font-normal text-muted-foreground">
          {filtros.includes('inicio') ? `De ${formatarData(de)} até ${formatarData(ate)}` : `Até ${formatarData(ate)}`}
        </span>
      </h2>
      {de > ate ? (
        <Vazio titulo="Período inválido" descricao="A data inicial precisa ser anterior à final." />
      ) : (
        <Conteudo relatorio={relatorio} consulta={consulta} />
      )}
    </>
  )
}

function Conteudo({ relatorio, consulta }: { relatorio: string; consulta: Consulta }) {
  switch (relatorio) {
    case 'fluxo':
      return <VisaoFluxo consulta={consulta} />
    case 'pendencias':
      return <VisaoPendencias consulta={consulta} />
    case 'balanco':
      return <VisaoBalanco consulta={consulta} />
    case 'metas':
      return <VisaoMetas consulta={consulta} />
    default:
      return <VisaoResumo consulta={consulta} porMes={relatorio === 'evolucao'} />
  }
}
