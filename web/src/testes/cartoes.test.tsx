import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test, vi } from 'vitest'
import type { Esquemas } from '@/lib/api'
import { formatarMoeda, hojeIso } from '@/lib/formatos'
import { abrir, enviadas, prepararServidor, responder } from '@/testes/apoio'

vi.setConfig({ testTimeout: 15000 })
prepararServidor()

const fatura: Esquemas['FaturaResumo'] = {
  id: null,
  cartaoId: 'k1',
  competencia: '2027-01-01',
  fechamento: '2027-01-03',
  vencimento: '2027-01-10',
  estado: 'aberta',
  saldoAnteriorCentavos: 1000,
  lancadoCentavos: 9000,
  totalCentavos: 10000,
  pagoCentavos: 0,
  agendadoCentavos: 0,
  restanteCentavos: 10000,
  podeFechar: true,
  podeReabrir: false,
}
const cartao: Esquemas['CartaoResumo'] = {
  id: 'k1',
  rev: 2,
  nome: 'Roxo',
  moeda: 'BRL',
  incluirNoTotal: true,
  arquivada: false,
  tipoLimite: 'total',
  limiteCentavos: 50000,
  diaVencimento: 10,
  diasFechamento: 7,
  contaPagamentoId: 'c1',
  titular: null,
  adicionais: [],
  primeiraFatura: '2027-01-01',
  saldoAnteriorCentavos: 1000,
  situacao: { emAbertoCentavos: 10000, disponivelCentavos: 40000, faturaAtual: fatura },
}
const conta = { id: 'c1', rev: 1, nome: 'Banco', tipo: 'corrente', moeda: 'BRL', arquivada: false }
const contaCartao = { ...conta, id: 'k1', nome: 'Roxo', tipo: 'cartao' }

const moeda = (centavos: number) => formatarMoeda(centavos).replace(/\s/g, ' ')
const pagina = (...itens: unknown[]) => ({ corpo: { itens, proximo: null } })
const enviada = (rota: string) => enviadas.find((requisicao) => requisicao.rota === rota)?.corpo

function cadastrar(...cartoes: unknown[]) {
  responder('GET /api/cartoes', pagina(...cartoes))
  responder('GET /api/contas', pagina(conta, contaCartao))
  for (const recurso of ['categorias', 'centros', 'projetos', 'contatos', 'tags']) responder(`GET /api/${recurso}`, pagina())
}

test('lista mostra fatura atual e limite disponível', async () => {
  cadastrar(cartao)
  responder('GET /api/cartoes/faturas', { corpo: [cartao.situacao.faturaAtual] })
  abrir('/cartoes')
  const linha = await screen.findByRole('link', { name: /Roxo/ })
  expect(linha).toHaveTextContent(moeda(10000))
  expect(linha).toHaveTextContent(`${moeda(40000)} disponível`)
})

test('cartão novo valida os dias e envia limite em centavos', async () => {
  cadastrar()
  responder('POST /api/cartoes', { corpo: cartao })
  abrir('/cartoes')
  await userEvent.click(await screen.findByRole('button', { name: 'Adicionar cartão' }))
  await userEvent.type(screen.getByLabelText('Nome'), 'Roxo')
  await userEvent.type(screen.getByLabelText('Limite'), '50000')
  await userEvent.type(screen.getByLabelText('Dia do vencimento'), '32')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))
  expect(await screen.findByText('Use de 1 a 31')).toBeInTheDocument()
  await userEvent.clear(screen.getByLabelText('Dia do vencimento'))
  await userEvent.type(screen.getByLabelText('Dia do vencimento'), '10')
  await userEvent.type(screen.getByLabelText('Adicionais'), 'Bia, Caio,')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))
  await waitFor(() =>
    expect(enviada('POST /api/cartoes')).toMatchObject({
      nome: 'Roxo',
      limiteCentavos: 50000,
      diaVencimento: 10,
      diasFechamento: 7,
      primeiraFatura: null,
      adicionais: ['Bia', 'Caio'],
    }),
  )
})

test('fechamento confere o valor e agenda o pagamento', async () => {
  cadastrar(cartao)
  const rota = '/api/cartoes/k1/faturas/2027-01-01'
  responder(`GET ${rota}`, { corpo: fatura })
  responder(`POST ${rota}/fechar`, { status: 409, corpo: { codigo: 'valor_divergente', title: 'O valor é diferente' } }, { corpo: fatura })
  abrir('/cartoes/k1')
  await userEvent.click(await screen.findByRole('button', { name: 'Fechar fatura' }))
  const janela = within(await screen.findByRole('dialog'))
  await userEvent.type(janela.getByLabelText('Valor da fatura'), '10000')
  await userEvent.click(janela.getByRole('button', { name: 'Fechar fatura' }))
  expect(await janela.findByText('O valor é diferente')).toBeInTheDocument()
  await userEvent.click(janela.getByRole('button', { name: 'Fechar fatura' }))
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  expect(enviada(`POST ${rota}/fechar`)).toEqual({ valorCentavos: 10000, agendarPagamento: true })
  expect(screen.getByRole('button', { name: 'Mês anterior' })).toBeDisabled()
})

test('pagamento vira transferência da conta para o cartão na fatura', async () => {
  cadastrar(cartao)
  responder('GET /api/cartoes/k1/faturas/2027-01-01', { corpo: fatura })
  responder('POST /api/lancamentos', { corpo: {} })
  abrir('/cartoes/k1')
  await userEvent.click(await screen.findByRole('button', { name: 'Registrar pagamento' }))
  await userEvent.click(await screen.findByRole('button', { name: 'Salvar' }))
  await waitFor(() =>
    expect(enviada('POST /api/lancamentos')).toMatchObject({
      contaId: 'c1',
      dataEfetiva: hojeIso(),
      fatura: '2027-01-01',
      itens: [{ tipo: 'transferencia', valorCentavos: -10000, contaDestinoId: 'k1' }],
    }),
  )
})

test('contas não lista cartões e o extrato mostra a fatura prevista sem ações', async () => {
  cadastrar(cartao)
  responder('GET /api/contas/saldos', { corpo: { ate: '2027-01-31', contas: [], totais: [] } })
  responder('GET /api/contas/c1/extrato', {
    corpo: {
      saldoAnteriorConfirmadoCentavos: 0,
      saldoAnteriorProjetadoCentavos: 0,
      itens: [
        {
          id: 'f1',
          lancamentoId: null,
          rev: 0,
          data: '2027-01-10',
          dataOriginal: '2027-01-10',
          descricao: 'Fatura Roxo',
          valorCentavos: -10000,
          status: 'agendado',
          origem: false,
          cartaoId: 'k1',
          saldoConfirmadoCentavos: 0,
          saldoProjetadoCentavos: -10000,
        },
      ],
      proximo: null,
    },
  })
  abrir('/contas')
  await userEvent.click(await screen.findByRole('link', { name: /Banco/ }))
  expect(await screen.findByText('Previsto')).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Ações de Fatura Roxo' })).not.toBeInTheDocument()
  expect(screen.queryByRole('link', { name: /Roxo/ })).not.toBeInTheDocument()
})
