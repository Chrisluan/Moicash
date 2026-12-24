import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test, vi } from 'vitest'
import type { Esquemas } from '@/lib/api'
import { abrir, enviadas, perfil, prepararServidor, responder } from '@/testes/apoio'

vi.setConfig({ testTimeout: 15000 })
prepararServidor()

const enviada = (rota: string) => enviadas.find((requisicao) => requisicao.rota === rota)?.corpo
const ativo: Esquemas['AtivoResumo'] = { id: 'a1', rev: 1, nome: 'Vale', classe: 'acao', codigo: 'VALE3', moeda: 'BRL', arquivada: false }
const dolar: Esquemas['AtivoResumo'] = { id: 'a2', rev: 1, nome: 'Apple', classe: 'exterior', codigo: 'AAPL', moeda: 'USD', arquivada: false }
const item: Esquemas['ItemCarteira'] = {
  ativoId: 'a1',
  nome: 'Vale',
  codigo: 'VALE3',
  classe: 'acao',
  moeda: 'BRL',
  quantidade: '100',
  precoMedio: '60.5',
  cotacao: null,
  cotacaoData: null,
  custoCentavos: 605000,
  valorCentavos: 605000,
  resultadoCentavos: 0,
  realizadoCentavos: 0,
  proventosCentavos: 0,
}
const carteira: Esquemas['Carteira'] = {
  custoCentavos: 605000,
  valorCentavos: 605000,
  resultadoCentavos: 0,
  realizadoCentavos: 0,
  proventosCentavos: 0,
  itens: [item],
  alocacao: [{ classe: 'acao', valorCentavos: 605000, percentual: 10000, alvo: 0, ajusteCentavos: 0 }],
}

function comAtivos() {
  responder('GET /api/ativos', { corpo: { itens: [ativo, dolar], proximo: null } })
  responder('GET /api/operacoes', { corpo: { itens: [], proximo: null } })
  responder('GET /api/investimentos/carteira', { corpo: carteira })
}

test('carteira mostra posição e envia só as cotações preenchidas', async () => {
  comAtivos()
  responder('PUT /api/investimentos/cotacoes', {})
  abrir('/investimentos')
  expect(await screen.findByText('BRL 60,5')).toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Atualizar cotações' }))
  await userEvent.type(await screen.findByLabelText('VALE3 (BRL)'), '66,10')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))
  await waitFor(() => expect(enviada('PUT /api/investimentos/cotacoes')).toMatchObject({ cotacoes: [{ ativoId: 'a1', valor: '66.10' }] }))
})

test('alocação só salva quando soma 100%', async () => {
  comAtivos()
  responder('PUT /api/investimentos/alvos', {})
  abrir('/investimentos/carteira')
  await userEvent.click(await screen.findByRole('button', { name: 'Definir alocação' }))
  await userEvent.type(await screen.findByLabelText('Ação (%)'), '60')
  expect(screen.getByRole('button', { name: 'Salvar' })).toBeDisabled()
  await userEvent.type(screen.getByLabelText('Tesouro Direto (%)'), '40')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))
  await waitFor(() =>
    expect(enviada('PUT /api/investimentos/alvos')).toEqual({
      alvos: [
        { classe: 'acao', percentual: 6000 },
        { classe: 'tesouro', percentual: 4000 },
      ],
    }),
  )
})

test('compra no exterior pede quantidade e câmbio', async () => {
  comAtivos()
  responder('POST /api/operacoes', { corpo: { id: 'o1' } })
  abrir('/investimentos/operacoes')
  await userEvent.click(await screen.findByRole('button', { name: 'Nova operação' }))
  const janela = await screen.findByRole('dialog')
  await userEvent.click(within(janela).getByRole('combobox', { name: 'Investimento' }))
  await userEvent.click(await screen.findByRole('option', { name: 'AAPL · Apple' }))
  await userEvent.click(within(janela).getByRole('button', { name: 'Salvar' }))
  expect(await within(janela).findByText('Informe a quantidade')).toBeInTheDocument()
  await userEvent.type(within(janela).getByLabelText('Quantidade'), '1,5')
  await userEvent.type(within(janela).getByLabelText('Valor total'), '30000')
  await userEvent.type(within(janela).getByLabelText('Quanto vale 1 USD em reais'), '5,43')
  await userEvent.click(within(janela).getByRole('button', { name: 'Salvar' }))
  await waitFor(() =>
    expect(enviada('POST /api/operacoes')).toMatchObject({ ativoId: 'a2', tipo: 'compra', quantidade: '1.5', valorCentavos: 30000, cambio: '5.43' }),
  )
})

test('nota importada deixa de fora o que já existe e pede o investimento', async () => {
  comAtivos()
  const linha: Esquemas['LinhaNota'] = {
    linha: 1,
    titulo: 'VALE ON NM',
    ativoId: null,
    tipo: 'compra',
    data: '2026-12-01',
    quantidade: '10',
    valorCentavos: 60000,
    custosCentavos: 20,
    impostoRetidoCentavos: 0,
    cambio: null,
    instituicao: null,
    jaExiste: false,
  }
  responder('POST /api/investimentos/notas/previa', { corpo: { linhas: [linha, { ...linha, linha: 2, ativoId: 'a1', jaExiste: true }] } })
  responder('POST /api/operacoes/lote', { corpo: { criadas: 1 } })
  vi.stubGlobal('FormData', class { append() {} })
  abrir('/investimentos/operacoes')
  await userEvent.click(await screen.findByRole('button', { name: 'Importar nota' }))
  await userEvent.upload(screen.getByLabelText('Nota de corretagem ou planilha'), new File(['x'], 'nota.pdf'))
  await userEvent.click(screen.getByRole('button', { name: 'Conferir arquivo' }))
  expect(await screen.findByRole('button', { name: 'Importar 1 operação' })).toBeDisabled()
  await userEvent.click(screen.getByRole('combobox', { name: 'Investimento da linha 1' }))
  await userEvent.click(await screen.findByRole('option', { name: 'VALE3' }))
  await userEvent.click(screen.getByRole('button', { name: 'Importar 1 operação' }))
  await waitFor(() => expect(enviada('POST /api/operacoes/lote')).toMatchObject({ operacoes: [{ ativoId: 'a1', quantidade: '10', custosCentavos: 20 }] }))
})

test('imposto mostra o DARF e o mês sem movimento fica de fora', async () => {
  const grupo = { resultadoCentavos: 0, compensadoCentavos: 0, baseCentavos: 0, impostoCentavos: 0, prejuizoCentavos: 0 }
  const mes = (numero: number): Esquemas['MesInvestimentos'] => ({
    mes: `2025-${String(numero).padStart(2, '0')}-01`,
    semRegra: false,
    vendasAcoesCentavos: 0,
    isentoAcoesCentavos: 0,
    comum: grupo,
    dayTrade: grupo,
    imobiliario: grupo,
    retidoUsadoCentavos: 0,
    darfBolsaCentavos: 0,
    darfBolsaAcumuladoCentavos: 0,
    vendasCriptoCentavos: 0,
    ganhoCriptoCentavos: 0,
    darfCriptoCentavos: 0,
  })
  const meses = Array.from({ length: 12 }, (_, indice) => mes(indice + 1))
  meses[2] = { ...meses[2], comum: { ...grupo, resultadoCentavos: 100000, baseCentavos: 100000, impostoCentavos: 15000 }, darfBolsaCentavos: 15000 }
  responder('GET /api/investimentos/imposto/2025', {
    corpo: {
      ano: 2025,
      darfBolsa: '6015',
      darfCripto: '4600',
      meses,
      exterior: { rendimentosCentavos: 0, resultadoVendasCentavos: 0, compensadoCentavos: 0, baseCentavos: 0, impostoCentavos: 0, prejuizoCentavos: 0 },
      bens: [],
      proventos: [],
    } satisfies Esquemas['AnoInvestimentos'],
  })
  abrir('/investimentos/imposto?ano=2025')
  expect(await screen.findByText('R$ 150,00')).toBeInTheDocument()
  expect(screen.getByText('03/2025')).toBeInTheDocument()
  expect(screen.queryByText('04/2025')).not.toBeInTheDocument()
})

test('sem acesso ao módulo, o menu some', async () => {
  responder('GET /api/eu', { corpo: { ...perfil, acessos: { ...perfil.acessos, investimentos: 'nenhum' } } })
  abrir('/recibos')
  expect(await screen.findByRole('link', { name: 'Recibos' })).toBeInTheDocument()
  expect(screen.queryByRole('link', { name: 'Investimentos' })).not.toBeInTheDocument()
})
