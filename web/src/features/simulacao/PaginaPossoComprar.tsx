import { useQuery } from '@tanstack/react-query'
import { CircleAlertIcon, CircleCheckIcon, CircleXIcon, type LucideIcon } from 'lucide-react'
import { type FormEvent, useId, useState } from 'react'
import { Dinheiro } from '@/componentes/Dinheiro'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { EntradaValor } from '@/componentes/CampoValor'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { type Opcao, Seletor } from '@/componentes/Seletor'
import { useCadastro } from '@/features/cadastros/recursos'
import { ListaNumeros } from '@/features/relatorios/Numeros'
import { api, type Esquemas, exigir } from '@/lib/api'
import { formatarData, formatarMes, formatarMoeda, hojeIso } from '@/lib/formatos'

type Resultado = Esquemas['ResultadoSimulacao']
type Consulta = { ContaId: string; ValorCentavos: number; Data: string; Parcelas: number }

const contasDeDinheiro = ['corrente', 'dinheiro', 'poupanca']

const vereditos: Record<Resultado['veredito'], { titulo: string; Icone: LucideIcon; cor: string }> = {
  pode: { titulo: 'Pode comprar', Icone: CircleCheckIcon, cor: 'var(--saldo-bom)' },
  atencao: { titulo: 'Dá para comprar, mas com cuidado', Icone: CircleAlertIcon, cor: 'var(--saldo-atencao)' },
  naoPode: { titulo: 'Não pode comprar agora', Icone: CircleXIcon, cor: 'var(--saldo-ruim)' },
}

export function PaginaPossoComprar() {
  return (
    <>
      <div>
        <h1 className="text-2xl font-semibold tracking-tight">Posso comprar?</h1>
        <p className="text-sm text-muted-foreground">Teste uma compra antes de fazer. Nada é lançado nas suas contas.</p>
      </div>
      <Simulador />
    </>
  )
}

function Simulador() {
  const { data: contas, error, isPending, refetch } = useCadastro('contas')
  const [consulta, setConsulta] = useState<Consulta>()
  if (isPending) return <Carregando />
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />

  const opcoes = contas
    .filter(({ arquivada }) => !arquivada)
    .filter(({ tipo, incluirNoTotal }) => tipo === 'cartao' || (incluirNoTotal && contasDeDinheiro.includes(tipo)))
    .map(({ id, nome, tipo }) => ({ valor: id, rotulo: tipo === 'cartao' ? `${nome} (cartão)` : nome }))
  if (opcoes.length === 0) {
    return <Vazio titulo="Nenhuma conta para pagar" descricao="Cadastre uma conta corrente, poupança, dinheiro ou um cartão." />
  }

  return (
    <>
      <Formulario opcoes={opcoes} aoSimular={setConsulta} />
      {consulta && <Resposta consulta={consulta} />}
    </>
  )
}

function Formulario({ opcoes, aoSimular }: { opcoes: Opcao[]; aoSimular: (consulta: Consulta) => void }) {
  const id = useId()
  const [valor, setValor] = useState(0)
  const [conta, setConta] = useState(opcoes[0].valor)
  const [parcelas, setParcelas] = useState('1')
  const [data, setData] = useState(hojeIso)

  const enviar = (evento: FormEvent) => {
    evento.preventDefault()
    aoSimular({ ContaId: conta, ValorCentavos: valor, Data: data, Parcelas: Number(parcelas) })
  }

  return (
    <form onSubmit={enviar} className="grid items-end gap-3 sm:grid-cols-2 lg:grid-cols-5">
      <div className="flex flex-col gap-1.5">
        <Label htmlFor={`${id}-valor`}>Valor da compra</Label>
        <EntradaValor id={`${id}-valor`} valor={valor} aoMudar={setValor} />
      </div>
      <div className="flex min-w-0 flex-col gap-1.5">
        <Label htmlFor={`${id}-conta`}>Pagar com</Label>
        <Seletor id={`${id}-conta`} valor={conta} aoMudar={setConta} opcoes={opcoes} />
      </div>
      <div className="flex flex-col gap-1.5">
        <Label htmlFor={`${id}-parcelas`}>Parcelas</Label>
        <Input
          id={`${id}-parcelas`}
          type="number"
          required
          min={1}
          max={48}
          value={parcelas}
          onChange={({ target }) => setParcelas(target.value)}
        />
      </div>
      <div className="flex flex-col gap-1.5">
        <Label htmlFor={`${id}-data`}>Quando</Label>
        <Input id={`${id}-data`} type="date" required min={hojeIso()} value={data} onChange={({ target }) => setData(target.value)} />
      </div>
      <Button type="submit" disabled={valor <= 0}>
        Posso comprar?
      </Button>
    </form>
  )
}

function Resposta({ consulta }: { consulta: Consulta }) {
  const { data, error, isPending, refetch } = useQuery({
    queryKey: ['relatorio', 'posso-comprar', consulta],
    queryFn: ({ signal }) => exigir(api.GET('/api/relatorios/posso-comprar', { signal, params: { query: consulta } })),
  })
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  if (isPending) return <Carregando />
  return <Parecer resultado={data} />
}

function motivosDe({ moeda, reservaCentavos, menorSaldoComCentavos, menorSaldoSemCentavos, dataMenorSaldo }: Resultado) {
  const formatar = (valor: number) => formatarMoeda(valor, moeda)
  const dia = formatarData(dataMenorSaldo)
  return {
    ficaNegativo: `Com essa compra seu saldo chega a ${formatar(menorSaldoComCentavos)} em ${dia}.`,
    jaFicaNegativo: `Mesmo sem a compra seu saldo já fica negativo (${formatar(menorSaldoSemCentavos)}).`,
    limiteInsuficiente: 'O cartão não tem limite disponível para essa compra.',
    abaixoDaReserva: `Seu saldo cai para ${formatar(menorSaldoComCentavos)} em ${dia}, abaixo da reserva de ${formatar(reservaCentavos)} (uma semana dos seus gastos).`,
    contaSemSaldo: 'No total o dinheiro dá, mas a conta que paga não terá saldo no dia: será preciso transferir.',
    semHistorico: 'Ainda não há gastos confirmados para calcular uma reserva de segurança.',
    parcelasAlemDaPrevisao: 'Há parcelas depois do período que a previsão alcança; elas não foram avaliadas.',
    cartaoSemContaDePagamento: 'Há cartão sem conta de pagamento: as faturas dele não entram na previsão.',
  } satisfies Record<Resultado['motivos'][number], string>
}

function Parecer({ resultado }: { resultado: Resultado }) {
  const { veredito, motivos, moeda, maximoCentavos, aPartirDe, menorSaldoSemCentavos, menorSaldoComCentavos, ate, meses } =
    resultado
  const { titulo, Icone, cor } = vereditos[veredito]
  const textos = motivosDe(resultado)

  return (
    <section aria-label="Resultado" className="flex flex-col gap-4">
      <Card style={{ borderColor: cor }} className="border-2">
        <CardContent className="flex flex-col gap-3">
          <h2 className="flex items-center gap-2 text-xl font-semibold">
            <Icone aria-hidden style={{ color: cor }} />
            {titulo}
          </h2>
          {motivos.map((motivo) => (
            <p key={motivo} className="text-sm">
              {textos[motivo]}
            </p>
          ))}
          {aPartirDe && <p className="text-sm font-medium">Pela previsão, a partir de {formatarData(aPartirDe)} já daria.</p>}
          <ListaNumeros
            numeros={[
              { rotulo: 'Cabe nessas condições até', valor: <Dinheiro centavos={maximoCentavos} moeda={moeda} /> },
              { rotulo: 'Menor saldo com a compra', valor: <Dinheiro centavos={menorSaldoComCentavos} moeda={moeda} /> },
              { rotulo: 'Menor saldo sem a compra', valor: <Dinheiro centavos={menorSaldoSemCentavos} moeda={moeda} /> },
            ]}
          />
        </CardContent>
      </Card>
      <div className="rounded-xl border">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Mês</TableHead>
              <TableHead className="text-right">Parcela</TableHead>
              <TableHead className="text-right">Fim do mês sem</TableHead>
              <TableHead className="text-right">Fim do mês com</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {meses.map((mes) => (
              <TableRow key={mes.mes}>
                <TableCell className="first-letter:uppercase">{formatarMes(mes.mes.slice(0, 7))}</TableCell>
                <TableCell className="text-right tabular-nums">
                  <Dinheiro centavos={mes.parcelasCentavos} moeda={moeda} saida />
                </TableCell>
                <TableCell className="text-right tabular-nums">
                  <Dinheiro centavos={mes.saldoSemCentavos} moeda={moeda} />
                </TableCell>
                <TableCell className="text-right font-medium tabular-nums">
                  <Dinheiro centavos={mes.saldoComCentavos} moeda={moeda} />
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </div>
      <p className="text-sm text-muted-foreground">
        Previsão até {formatarData(ate)} somando suas contas, poupança e dinheiro. Ela só conhece o que está lançado ou
        repetindo: gastos do dia a dia que você ainda não agendou não entram.
      </p>
    </section>
  )
}
