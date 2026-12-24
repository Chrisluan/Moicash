import { useQuery } from '@tanstack/react-query'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Progress } from '@/components/ui/progress'
import { Carregando, Falha } from '@/componentes/Estados'
import { api, exigir } from '@/lib/api'
import { formatarData, formatarMegabytes, formatarMoeda } from '@/lib/formatos'

export function PlanoAtual() {
  const { data: plano, error, isPending, refetch } = useQuery({
    queryKey: ['plano'],
    queryFn: ({ signal }) => exigir(api.GET('/api/plano', { signal })),
    staleTime: 0,
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const { nome, precoCentavos, venceEm, vencida, uso } = plano
  const usos = [
    { rotulo: 'Lançamentos criados no mês', usado: uso.lancamentos, limite: plano.lancamentosMes, texto: String },
    {
      rotulo: 'Anexos',
      usado: uso.anexosBytes,
      limite: plano.anexosMb === null ? null : plano.anexosMb * 1024 * 1024,
      texto: formatarMegabytes,
    },
    { rotulo: 'Pessoas além do dono', usado: uso.usuariosExtras, limite: plano.usuariosExtras, texto: String },
    { rotulo: 'Moedas além do real', usado: uso.moedasExtras, limite: plano.moedasExtras, texto: String },
  ]

  return (
    <div className="flex flex-col gap-4">
      <p>
        <span className="font-medium">{nome ?? 'Sem plano definido'}</span>
        <span className="block text-sm text-muted-foreground">
          {[
            nome === null && 'Este espaço não tem limites de uso',
            precoCentavos > 0 && `${formatarMoeda(precoCentavos)} por mês`,
            venceEm && !vencida && `Vale até ${formatarData(venceEm)}`,
          ]
            .filter(Boolean)
            .join(' · ')}
        </span>
      </p>
      {vencida && venceEm && (
        <Alert variant="destructive">
          <AlertDescription>
            A assinatura venceu em {formatarData(venceEm)}. Você ainda pode consultar e exportar tudo, mas não pode alterar.
          </AlertDescription>
        </Alert>
      )}
      <dl className="grid gap-4 sm:grid-cols-2">
        {usos.map(({ rotulo, usado, limite, texto }) => (
          <div key={rotulo} className="flex flex-col gap-1.5">
            <dt className="text-sm text-muted-foreground">{rotulo}</dt>
            <dd className="font-medium tabular-nums">
              {texto(usado)}
              {limite !== null && ` de ${texto(limite)}`}
            </dd>
            {limite !== null && <Progress aria-label={rotulo} value={limite === 0 ? 100 : Math.min(100, (usado / limite) * 100)} />}
          </div>
        ))}
      </dl>
    </div>
  )
}
