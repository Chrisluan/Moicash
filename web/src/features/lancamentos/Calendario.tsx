import { Carregando, Falha } from '@/componentes/Estados'
import { ListaLancamentos } from '@/features/lancamentos/ListaLancamentos'
import type { Filtros } from '@/features/lancamentos/useLancamentos'
import { useFluxoDiario, useMoedas } from '@/features/relatorios/useRelatorios'
import { cn } from '@/lib/utils'
import { formatarCompacto, formatarComSinal, formatarData, formatarMoeda } from '@/lib/formatos'

const semana = ['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb']

type Propriedades = { de: string; ate: string; dia: string; filtros: Filtros; aoEscolher: (dia: string) => void }

export function Calendario({ de, ate, dia, filtros, aoEscolher }: Propriedades) {
  const { principal } = useMoedas()
  const { data, error, isPending, refetch } = useFluxoDiario({ De: de, Ate: ate, Moeda: principal })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const [ano, mes] = de.split('-').map(Number)
  const vazios = new Date(ano, mes - 1, 1).getDay()
  const escolhido = dia >= de && dia <= ate ? dia : ''

  return (
    <>
      <p className="text-sm text-muted-foreground">
        Movimento e saldo previsto de cada dia em {principal}, com todas as contas. Escolha um dia para ver os lançamentos.
      </p>
      <div className="grid grid-cols-7 gap-1 text-center text-xs text-muted-foreground" aria-hidden>
        {semana.map((nome) => (
          <span key={nome}>{nome}</span>
        ))}
      </div>
      <ol className="grid grid-cols-7 gap-1">
        {data.dias.map(({ data: data_, movimentoCentavos, saldoCentavos }, indice) => (
          <li key={data_} style={indice === 0 ? { gridColumnStart: vazios + 1 } : undefined}>
            <button
              type="button"
              aria-pressed={data_ === escolhido}
              aria-label={`${formatarData(data_)}, movimento ${formatarComSinal(movimentoCentavos, principal)}, saldo ${formatarMoeda(saldoCentavos, principal)}`}
              onClick={() => aoEscolher(data_ === escolhido ? '' : data_)}
              className={cn(
                'flex min-h-16 w-full flex-col items-start gap-1 rounded-lg border p-1 text-left text-xs tabular-nums hover:bg-accent sm:min-h-20 sm:p-2',
                data_ === data.hoje && 'border-primary',
                data_ === escolhido && 'bg-accent',
              )}
            >
              <span className="font-medium">{Number(data_.slice(8))}</span>
              {movimentoCentavos !== 0 && (
                <span className={cn('w-full max-sm:text-[0.65rem] max-sm:leading-tight', movimentoCentavos < 0 && 'text-destructive')}>
                  {movimentoCentavos > 0 ? '+' : ''}
                  {formatarCompacto(movimentoCentavos).replace('\u00a0', ' ')}
                </span>
              )}
              <span className="mt-auto hidden text-muted-foreground sm:inline">{formatarCompacto(saldoCentavos)}</span>
            </button>
          </li>
        ))}
      </ol>
      {escolhido && (
        <ListaLancamentos key={escolhido} filtros={{ ...filtros, De: escolhido, Ate: escolhido }} vazio="Nada lançado neste dia." />
      )}
    </>
  )
}
