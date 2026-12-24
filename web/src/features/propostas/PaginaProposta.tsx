import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ArrowLeftIcon, PrinterIcon } from 'lucide-react'
import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { toast } from 'sonner'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Confirmacao } from '@/componentes/Confirmacao'
import { Carregando, Falha } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { usePodeEditar } from '@/features/conta/useAcesso'
import { usePerfil } from '@/features/conta/usePerfil'
import { FormularioProposta } from '@/features/propostas/FormularioProposta'
import { FormularioVenda } from '@/features/propostas/FormularioVenda'
import { alvoDe, type Proposta, rotuloSituacao } from '@/features/propostas/situacoes'
import { CartaoNumeros } from '@/features/relatorios/Numeros'
import { api, exigir, mensagemDe } from '@/lib/api'
import { formatarData, formatarMoeda } from '@/lib/formatos'

export function PaginaProposta() {
  const { id = '' } = useParams()
  const { data: perfil } = usePerfil()
  const podeEditar = usePodeEditar('lancamentos')
  const { data: proposta, error, isPending, refetch } = useQuery({
    queryKey: ['propostas', id],
    queryFn: ({ signal }) => exigir(api.GET('/api/propostas/{id}', { signal, params: { path: { id } } })),
  })
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />

  return (
    <>
      <div className="flex flex-wrap justify-between gap-2 print:hidden">
        <Button asChild variant="ghost">
          <Link to="/propostas">
            <ArrowLeftIcon />
            Propostas
          </Link>
        </Button>
        <Button variant="outline" onClick={() => window.print()}>
          <PrinterIcon />
          Imprimir
        </Button>
      </div>
      {podeEditar && proposta.situacao !== 'vendida' && <Acoes proposta={proposta} />}
      {proposta.recebimento && (
        <div className="print:hidden">
          <Recebimento recebimento={proposta.recebimento} total={proposta.totalCentavos} />
        </div>
      )}
      <Documento proposta={proposta} empresa={perfil?.espacoAtual?.nome ?? ''} />
    </>
  )
}

function Recebimento({ recebimento, total }: { recebimento: NonNullable<Proposta['recebimento']>; total: number }) {
  const { parcelas, parcelasRecebidas, recebidoCentavos, proximoVencimento } = recebimento
  return (
    <CartaoNumeros
      numeros={[
        { rotulo: 'Recebido', valor: formatarMoeda(recebidoCentavos) },
        { rotulo: 'Falta receber', valor: formatarMoeda(total - recebidoCentavos) },
        { rotulo: 'Parcelas recebidas', valor: `${parcelasRecebidas} de ${parcelas}` },
        { rotulo: 'Próximo vencimento', valor: proximoVencimento ? formatarData(proximoVencimento) : '—' },
      ]}
    />
  )
}

function Acoes({ proposta }: { proposta: Proposta }) {
  const [janela, setJanela] = useState<'editar' | 'vender'>()
  const consultas = useQueryClient()
  const navegar = useNavigate()
  const fechar = () => setJanela(undefined)
  const aoFalhar = (erro: unknown) => toast.error(mensagemDe(erro))
  const { mutate: mudar, isPending } = useMutation({
    mutationFn: (situacao: Proposta['situacao']) =>
      exigir(api.POST('/api/propostas/{id}/situacao', { params: alvoDe(proposta), body: { situacao } })),
    onSuccess: () => consultas.invalidateQueries({ queryKey: ['propostas'] }),
    onError: aoFalhar,
  })
  const { mutate: excluir } = useMutation({
    mutationFn: () => exigir(api.DELETE('/api/propostas/{id}', { params: alvoDe(proposta) })),
    onSuccess: async () => {
      await navegar('/propostas')
      await consultas.invalidateQueries({ queryKey: ['propostas', 'lista'] })
    },
    onError: aoFalhar,
  })

  return (
    <div className="flex flex-wrap gap-2 print:hidden">
      <Button onClick={() => setJanela('vender')}>Registrar venda</Button>
      {proposta.situacao !== 'enviada' && (
        <Button variant="outline" disabled={isPending} onClick={() => mudar('enviada')}>
          Marcar como enviada
        </Button>
      )}
      {proposta.situacao === 'enviada' && (
        <Button variant="outline" disabled={isPending} onClick={() => mudar('recusada')}>
          Marcar como recusada
        </Button>
      )}
      <Button variant="outline" onClick={() => setJanela('editar')}>
        Editar
      </Button>
      <Confirmacao
        gatilho={<Button variant="ghost">Excluir</Button>}
        titulo={`Excluir a proposta ${proposta.numero}?`}
        descricao="Não é possível desfazer."
        acao="Excluir"
        aoConfirmar={excluir}
      />
      <JanelaEdicao aberta={janela === 'editar'} aoMudar={fechar} titulo="Editar proposta" descricao="Descreva o que será entregue e por quanto.">
        <FormularioProposta atual={proposta} aoSalvar={fechar} />
      </JanelaEdicao>
      <JanelaEdicao
        aberta={janela === 'vender'}
        aoMudar={fechar}
        titulo="Registrar venda"
        descricao={`Cria os lançamentos a receber de ${formatarMoeda(proposta.totalCentavos)}.`}
      >
        <FormularioVenda proposta={proposta} aoVender={fechar} />
      </JanelaEdicao>
    </div>
  )
}

function Documento({ proposta, empresa }: { proposta: Proposta; empresa: string }) {
  return (
    <article className="flex flex-col gap-6 rounded-xl border p-4 sm:p-8 print:border-0 print:p-0">
      <header className="flex flex-wrap items-start justify-between gap-2">
        <div className="min-w-0">
          <p className="text-sm text-muted-foreground">
            {empresa} · Proposta nº {proposta.numero}
          </p>
          <h1 className="text-2xl font-semibold tracking-tight break-words">{proposta.titulo}</h1>
          <p>Para {proposta.contato}</p>
        </div>
        <Badge variant="outline" className="print:hidden">
          {rotuloSituacao(proposta)}
        </Badge>
      </header>
      <ul className="divide-y border-y">
        {proposta.itens.map(({ descricao, quantidade, valorUnitarioCentavos }, indice) => (
          <li key={`${indice}-${descricao}`} className="flex justify-between gap-4 py-3">
            <span className="min-w-0 break-words">{descricao}</span>
            <span className="text-right tabular-nums">
              {quantidade.replace('.', ',')} × {formatarMoeda(valorUnitarioCentavos)}
            </span>
          </li>
        ))}
      </ul>
      <dl className="ml-auto grid w-full max-w-xs gap-1">
        {proposta.descontoCentavos > 0 && (
          <div className="flex justify-between">
            <dt>Desconto</dt>
            <dd className="tabular-nums">{formatarMoeda(-proposta.descontoCentavos)}</dd>
          </div>
        )}
        <div className="flex justify-between text-lg font-semibold">
          <dt>Total</dt>
          <dd className="tabular-nums">{formatarMoeda(proposta.totalCentavos)}</dd>
        </div>
      </dl>
      {proposta.observacao && <p className="whitespace-pre-line">{proposta.observacao}</p>}
      <p className="text-sm text-muted-foreground">
        Emitida em {formatarData(proposta.data)}
        {proposta.validaAte && `, válida até ${formatarData(proposta.validaAte)}`}
      </p>
    </article>
  )
}
