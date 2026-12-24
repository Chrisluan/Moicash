import { useQuery } from '@tanstack/react-query'
import { ArrowLeftIcon, PrinterIcon } from 'lucide-react'
import { Link, useParams } from 'react-router'
import { Button } from '@/components/ui/button'
import { Carregando, Falha } from '@/componentes/Estados'
import { api, exigir } from '@/lib/api'
import { formatarData, formatarDocumento, formatarMoeda } from '@/lib/formatos'

export function PaginaRecibo() {
  const { id = '' } = useParams()
  const { data: recibo, error, isPending, refetch } = useQuery({
    queryKey: ['recibos', id],
    queryFn: ({ signal }) => exigir(api.GET('/api/recibos/{id}', { signal, params: { path: { id } } })),
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  const { numero, valorCentavos, valorPorExtenso, pagador, pagadorDocumento, recebedor, recebedorDocumento, referente, data } = recibo

  return (
    <>
      <div className="flex justify-between gap-2 print:hidden">
        <Button asChild variant="ghost">
          <Link to="/recibos">
            <ArrowLeftIcon />
            Recibos
          </Link>
        </Button>
        <Button onClick={() => window.print()}>
          <PrinterIcon />
          Imprimir
        </Button>
      </div>
      <article className="mx-auto flex w-full max-w-2xl flex-col gap-8 rounded-xl border p-6 sm:p-10 print:border-black">
        <header className="flex flex-wrap items-baseline justify-between gap-2">
          <h1 className="text-2xl font-semibold tracking-tight">Recibo nº {numero}</h1>
          <p className="text-2xl font-semibold tabular-nums">{formatarMoeda(valorCentavos)}</p>
        </header>
        <p className="leading-7">
          Recebi de <Parte nome={pagador} documento={pagadorDocumento} /> a quantia de <strong>{valorPorExtenso}</strong>, referente a{' '}
          {referente}.
        </p>
        <p>Data do pagamento: {formatarData(data)}</p>
        <footer className="mt-12 border-t border-foreground pt-2 text-center">
          <Parte nome={recebedor} documento={recebedorDocumento} />
        </footer>
      </article>
    </>
  )
}

function Parte({ nome, documento }: { nome: string; documento: string | null }) {
  return (
    <>
      <strong>{nome}</strong>
      {documento && `, ${documento.length === 11 ? 'CPF' : 'CNPJ'} ${formatarDocumento(documento)}`}
    </>
  )
}
