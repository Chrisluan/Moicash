import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test, vi } from 'vitest'
import type { Esquemas } from '@/lib/api'
import { faixaDoSaldo, trechosDoSaldo } from '@/features/relatorios/faixasSaldo'
import { ListaNumeros } from '@/features/relatorios/Numeros'
import { numerosPendencias } from '@/features/relatorios/numerosPendencias'
import { baixar } from '@/lib/baixar'
import { formatarMoeda, hojeIso } from '@/lib/formatos'
import { abrir, enviadas, perfil, preferencias, prepararServidor, responder, renderizar } from '@/testes/apoio'

vi.mock('@/lib/baixar', () => ({ baixar: vi.fn() }))
vi.setConfig({ testTimeout: 15000 })
prepararServidor()

const conta = { id: 'c1', rev: 1, nome: 'Banco', tipo: 'corrente', moeda: 'BRL', arquivada: false }
const meta: Esquemas['MetaResumo'] = {
  id: 'm1',
  rev: 4,
  nome: 'Mercado do mês',
  tipo: 'categoria',
  valorCentavos: 10000,
  inicio: '2026-01-01',
  fim: null,
  categoriaId: 'k1',
  centroId: null,
  projetoId: null,
  moeda: 'BRL',
  arquivada: false,
}
const andamento: Esquemas['AcompanhamentoMeta'] = {
  id: 'm1',
  nome: 'Mercado do mês',
  tipo: 'categoria',
  teto: true,
  moeda: 'BRL',
  planejadoCentavos: 10000,
  confirmadoCentavos: 12000,
  projetadoCentavos: 15000,
}
const resumo: Esquemas['ResumoPeriodo'] = {
  moeda: 'BRL',
  receitasCentavos: 50000,
  despesasCentavos: -12000,
  resultadoCentavos: 38000,
  meses: [{ mes: '2026-12-01', receitasCentavos: 50000, despesasCentavos: -12000, resultadoCentavos: 38000 }],
  grupos: [
    { id: null, nome: 'Não informado', receitasCentavos: 50000, despesasCentavos: 0, resultadoCentavos: 50000, porMesCentavos: [50000] },
    { id: 'k1', nome: 'Mercado', receitasCentavos: 0, despesasCentavos: -12000, resultadoCentavos: -12000, porMesCentavos: [-12000] },
  ],
}

const fluxoDiario: Esquemas['FluxoDiario'] = {
  moeda: 'BRL',
  hoje: '2026-12-02',
  minimoCentavos: 5000,
  saldoInicialCentavos: 8000,
  saldoFinalCentavos: 9000,
  dias: [
    { data: '2026-12-01', movimentoCentavos: -5000, saldoCentavos: 3000 },
    { data: '2026-12-02', movimentoCentavos: -4000, saldoCentavos: -1000 },
    { data: '2026-12-03', movimentoCentavos: 10000, saldoCentavos: 9000 },
  ],
}

const moeda = (centavos: number) => formatarMoeda(centavos).replace(/\s/g, ' ')
const pagina = (...itens: unknown[]) => ({ corpo: { itens, proximo: null } })
const enviada = (rota: string) => enviadas.find((requisicao) => requisicao.rota === rota)?.corpo

function cadastrar() {
  responder('GET /api/contas', pagina(conta))
  responder('GET /api/metas', pagina(meta))
  responder('GET /api/categorias', pagina({ id: 'k1', rev: 1, nome: 'Mercado', tipo: 'despesa', paiId: null, arquivada: false }))
  for (const recurso of ['cartoes', 'centros', 'projetos']) responder(`GET /api/${recurso}`, pagina())
  responder('GET /api/metas/acompanhamento', { corpo: [andamento] })
  responder('GET /api/relatorios/resumo', { corpo: resumo })
  responder('GET /api/relatorios/fluxo-diario', { corpo: fluxoDiario })
  responder('GET /api/relatorios/disponivel', {
    corpo: {
      moeda: 'BRL',
      disponivelCentavos: 2500,
      reservaCentavos: 5000,
      menorSaldoCentavos: 7500,
      dataMenorSaldo: '2026-12-10',
      ate: '2027-12-02',
      cartaoSemContaDePagamento: false,
    },
  })
  responder('GET /api/contas/saldos', {
    corpo: { ate: '2026-12-31', contas: [], totais: [{ moeda: 'BRL', confirmadoCentavos: 700, projetadoCentavos: 900 }] },
  })
  responder('GET /api/cartoes/faturas', { corpo: [] })
  responder('GET /api/relatorios/pendencias', { corpo: { ate: '2026-12-31', totais: [], itens: [], proximo: null } })
}

test('visão geral mostra os quadros na ordem salva e guarda a mudança', async () => {
  cadastrar()
  responder('GET /api/preferencias', { corpo: { ...preferencias, rev: 3, painel: ['metas', 'saldos', 'categorias'] } })
  responder('PUT /api/preferencias', { corpo: { ...preferencias, rev: 4, painel: ['saldos', 'metas'] } })
  abrir()
  expect(await screen.findByText(moeda(700))).toBeInTheDocument()
  expect(await screen.findByText('Acima do limite')).toBeInTheDocument()
  expect(await screen.findByText(moeda(12000))).toBeInTheDocument()
  const titulos = () => screen.getAllByRole('heading', { level: 2 }).map((titulo) => titulo.textContent)
  expect(titulos()).toEqual(['Pode gastar sem comprometer nada', 'Evolução do saldo', 'Metas', 'Saldos', 'Gastos por categoria'])
  expect(await screen.findByText(moeda(2500))).toBeInTheDocument()

  await userEvent.click(screen.getByRole('button', { name: 'Personalizar' }))
  const janela = within(await screen.findByRole('dialog'))
  await userEvent.click(janela.getByRole('button', { name: 'Subir Saldos' }))
  await userEvent.click(janela.getByRole('switch', { name: 'Gastos por categoria' }))
  await userEvent.click(janela.getByRole('button', { name: 'Salvar' }))
  await waitFor(() => expect(titulos()).toEqual(['Pode gastar sem comprometer nada', 'Evolução do saldo', 'Saldos', 'Metas']))
  expect(enviada('PUT /api/preferencias')).toEqual({
    painel: ['saldos', 'metas'],
    avisarVencimentos: true,
    avisarPorEmail: false,
    antecedenciaDias: 1,
    hora: 8,
  })
})

test('evolução do saldo troca de mês pela seta e filtra por datas', async () => {
  cadastrar()
  const router = abrir('/?mes=2026-12')
  const filtros = () => decodeURIComponent(router.state.location.search)
  expect(await screen.findByText('Menor saldo, em 02/12/2026')).toBeInTheDocument()
  expect(screen.getByText('Abaixo de zero', { selector: '[data-slot=badge]' })).toBeInTheDocument()
  expect(screen.getByText(`De zero até ${moeda(5000)}`)).toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Próximo mês' }))
  expect(filtros()).toBe('?mes=2027-01')
  await userEvent.click(screen.getByRole('button', { name: 'Escolher datas' }))
  fireEvent.change(screen.getByLabelText('Até'), { target: { value: '2027-01-10' } })
  expect(filtros()).toBe('?mes=2027-01&de=2027-01-01&ate=2027-01-10')
  fireEvent.change(screen.getByLabelText('De'), { target: { value: '2027-01-11' } })
  expect(await screen.findByText('Período inválido')).toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Ver por mês' }))
  expect(filtros()).toBe('?mes=2027-01')
})

test('o mês escolhido vale para todos os quadros da visão geral', async () => {
  cadastrar()
  responder('GET /api/cartoes', pagina({ id: 'v1', rev: 1, nome: 'Visa', moeda: 'BRL', arquivada: false, situacao: null }))
  responder('GET /api/cartoes/faturas', {
    corpo: [{ cartaoId: 'v1', competencia: '2020-02-01', vencimento: '2020-02-10', totalCentavos: 4321 }],
  })
  const router = abrir('/?mes=2020-03')
  await userEvent.click(await screen.findByRole('button', { name: 'Mês anterior' }))
  expect(router.state.location.search).toBe('?mes=2020-02')
  expect(await screen.findByText('Em 29/02/2020')).toBeInTheDocument()
  expect(screen.queryByText('Hoje')).not.toBeInTheDocument()
  expect(await screen.findByRole('link', { name: /Visa/ })).toHaveAttribute('href', '/cartoes/v1?mes=2020-02')
  expect(screen.getByRole('link', { name: 'Ver Gastos por categoria' })).toHaveAttribute(
    'href',
    '/relatorios/totais?de=2020-02-01&ate=2020-02-29',
  )
  const consultas = (rota: string) =>
    enviadas
      .filter((requisicao) => requisicao.rota === `GET /api/${rota}`)
      .map(({ consulta }) => Object.fromEntries(consulta.slice(1).split('&').map((par) => par.toLowerCase().split('='))) as unknown)
  const doMes = expect.objectContaining({ de: '2020-02-01', ate: '2020-02-29' }) as unknown
  await waitFor(() => {
    for (const rota of ['relatorios/fluxo-diario', 'relatorios/resumo', 'relatorios/pendencias', 'metas/acompanhamento', 'cartoes/faturas']) {
      expect(consultas(rota)).toContainEqual(doMes)
    }
    expect(consultas('contas/saldos')).toContainEqual({ ate: '2020-02-29' })
    expect(consultas('relatorios/resumo')).toContainEqual(expect.objectContaining({ de: '2019-09-01', ate: '2020-02-29' }))
  })
})

test('sem nada a pagar, o zero aparece sem sinal', () => {
  const zerado = { moeda: 'BRL', quantidadeVencidas: 0, quantidadeAVencer: 0, pagarVencidoCentavos: 0, pagarAVencerCentavos: 0, receberVencidoCentavos: 0, receberAVencerCentavos: 0 }
  renderizar(<ListaNumeros numeros={numerosPendencias(zerado)} />)
  expect(screen.getAllByText(moeda(0))).toHaveLength(4)
})

test('ganhos por categoria separam o já recebido do agendado', async () => {
  cadastrar()
  responder('GET /api/preferencias', { corpo: { ...preferencias, painel: ['ganhos'] } })
  const grupo = { despesasCentavos: 0, resultadoCentavos: 0, porMesCentavos: [] }
  const total = {
    ...resumo,
    receitasCentavos: 70000,
    grupos: [
      { ...grupo, id: 'g1', nome: 'Vendas', receitasCentavos: 20000 },
      { ...grupo, id: 'g2', nome: 'Salário', receitasCentavos: 50000 },
      { ...grupo, id: 'g3', nome: 'Mercado', receitasCentavos: 0, despesasCentavos: -900 },
    ],
  }
  responder('GET /api/relatorios/resumo', { corpo: total }, { corpo: { ...total, receitasCentavos: 50000 } })
  abrir('/?mes=2020-02')
  expect(await screen.findByText('Já recebido')).toBeInTheDocument()
  expect(screen.getByText('Total com agendados').parentElement).toHaveTextContent(moeda(70000))
  const nomes = screen.getAllByText(/^(Vendas|Salário|Mercado)$/).map((nome) => nome.textContent)
  expect(nomes).toEqual(['Salário', 'Vendas'])
  const consultas = enviadas.filter(({ rota }) => rota === 'GET /api/relatorios/resumo').map(({ consulta }) => consulta)
  expect(consultas).toHaveLength(2)
  expect(consultas[1]).toContain('SomenteConfirmados=true')
})

test('no mês atual, a pagar e receber inclui as atrasadas', async () => {
  cadastrar()
  abrir()
  await waitFor(() => expect(enviadas.some(({ rota }) => rota === 'GET /api/relatorios/pendencias')).toBe(true))
  expect(enviadas.find(({ rota }) => rota === 'GET /api/relatorios/pendencias')?.consulta.toLowerCase()).not.toContain('de=')
})

test('faixas do saldo mudam no mínimo e no zero', () => {
  expect([-1, 0, 4999, 5000].map((saldo) => faixaDoSaldo(saldo, 5000))).toEqual(['ruim', 'atencao', 'atencao', 'bom'])
  expect(faixaDoSaldo(0, 0)).toBe('bom')
  expect(trechosDoSaldo([75, -25, -25], 25)).toEqual([
    { inicio: 0, fim: 0.25, faixa: 'bom' },
    { inicio: 0.25, fim: 0.375, faixa: 'atencao' },
    { inicio: 0.375, fim: 1, faixa: 'ruim' },
  ])
  expect(trechosDoSaldo([30, 30, 90], 25)).toEqual([{ inicio: 0, fim: 1, faixa: 'bom' }])
})

test('sem acesso a relatórios, os quadros e o menu somem', async () => {
  cadastrar()
  responder('GET /api/eu', { corpo: { ...perfil, acessos: { lancamentos: 'leitura', cadastros: 'leitura' } } })
  abrir()
  expect(await screen.findByRole('heading', { name: 'Saldos' })).toBeInTheDocument()
  expect(screen.queryByRole('heading', { name: 'Metas' })).not.toBeInTheDocument()
  expect(screen.queryByRole('heading', { name: 'Evolução do saldo' })).not.toBeInTheDocument()
  expect(screen.queryByRole('link', { name: 'Relatórios' })).not.toBeInTheDocument()
})

test('meta nova exige o alvo e envia centavos e mês', async () => {
  cadastrar()
  responder('POST /api/metas', { corpo: meta })
  abrir('/metas')
  await userEvent.click(await screen.findByRole('button', { name: 'Adicionar meta' }))
  await userEvent.type(screen.getByLabelText('Nome'), 'Gastos')
  await userEvent.type(screen.getByLabelText('Valor por mês'), '50000')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))
  expect(await screen.findByText('Escolha uma opção')).toBeInTheDocument()
  await userEvent.click(screen.getByRole('combobox', { name: 'Categoria' }))
  await userEvent.click(await screen.findByRole('option', { name: 'Mercado' }))
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))
  await waitFor(() =>
    expect(enviada('POST /api/metas')).toMatchObject({
      nome: 'Gastos',
      tipo: 'categoria',
      categoriaId: 'k1',
      centroId: null,
      valorCentavos: 50000,
      inicio: `${hojeIso().slice(0, 7)}-01`,
      fim: null,
    }),
  )
})

test('relatório soma, detalha o grupo e exporta', async () => {
  cadastrar()
  responder(
    'GET /api/relatorios/itens',
    pagina({ id: 'i1', lancamentoId: 'l1', data: '2026-12-10', descricao: 'Feira', valorCentavos: -12000, confirmado: false }),
  )
  responder('GET /api/relatorios/exportar/totais', { corpo: 'conteudo' })
  abrir('/relatorios?de=2026-12-01&ate=2026-12-31')
  const tabela = within(await screen.findByRole('table'))
  expect(tabela.getByRole('row', { name: /^Total/ })).toHaveTextContent(moeda(38000))
  await userEvent.click(tabela.getByRole('button', { name: 'Mercado' }))
  expect(await screen.findByText('Feira')).toBeInTheDocument()
  await userEvent.keyboard('{Escape}')
  await userEvent.click(screen.getByRole('button', { name: 'Exportar' }))
  await userEvent.click(await screen.findByRole('menuitem', { name: 'Planilha (XLSX)' }))
  await waitFor(() => expect(baixar).toHaveBeenCalledWith(expect.anything(), 'totais-2026-12-31.xlsx'))
})

test('período invertido não consulta o servidor', async () => {
  cadastrar()
  abrir('/relatorios/fluxo?de=2026-12-31&ate=2026-12-01')
  expect(await screen.findByText('Período inválido')).toBeInTheDocument()
  expect(enviadas.some(({ rota }) => rota.includes('/relatorios/fluxo'))).toBe(false)
})

test('sino mostra avisos não lidos e marca como lidos', async () => {
  const aviso = { id: 'n1', tipo: 'vencimentos', data: '2026-12-10', titulo: '1 pendência vencida', texto: 'Aluguel', lida: false }
  const naoLida = { corpo: { itens: [aviso], naoLidas: 1, proximo: null } }
  responder(
    'GET /api/notificacoes',
    naoLida,
    naoLida,
    { corpo: { itens: [{ ...aviso, lida: true }], naoLidas: 0, proximo: null } },
  )
  responder('POST /api/notificacoes/ler-todas', {})
  abrir('/conta')
  await userEvent.click(await screen.findByRole('button', { name: 'Avisos, 1 não lidos' }))
  expect(await screen.findByText('Novo')).toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Marcar como lidos' }))
  await waitFor(() => expect(screen.queryByText('Novo')).not.toBeInTheDocument())
  expect(screen.getByText('1 pendência vencida')).toBeInTheDocument()
})

test('lembretes enviam horário e antecedência como números', async () => {
  responder('PUT /api/preferencias', { corpo: { ...preferencias, rev: 1, avisarPorEmail: true } })
  abrir('/conta')
  await userEvent.click(await screen.findByRole('switch', { name: 'Enviar também por e-mail' }))
  await userEvent.click(screen.getByRole('button', { name: 'Salvar lembretes' }))
  await waitFor(() =>
    expect(enviada('PUT /api/preferencias')).toEqual({
      painel: preferencias.painel,
      avisarVencimentos: true,
      avisarPorEmail: true,
      antecedenciaDias: 1,
      hora: 8,
    }),
  )
})
