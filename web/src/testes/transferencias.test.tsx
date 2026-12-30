import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test, vi } from 'vitest'
import type { Esquemas } from '@/lib/api'
import { formatarMoeda } from '@/lib/formatos'
import { abrir, enviadas, preferencias, prepararServidor, responder } from '@/testes/apoio'

vi.setConfig({ testTimeout: 15000 })
prepararServidor()

const banco: Esquemas['ContaResumo'] = {
  id: 'c1',
  rev: 1,
  nome: 'Banco',
  tipo: 'corrente',
  moeda: 'BRL',
  saldoInicialCentavos: 0,
  saldoInicialData: '2026-01-01',
  incluirNoTotal: true,
  arquivada: false,
}
const regra: Esquemas['TransferenciaResumo'] = {
  id: 'r1',
  rev: 1,
  nome: 'Reserva',
  contaOrigemId: 'c1',
  contaDestinoId: 'c2',
  tipo: 'percentual',
  percentualCentesimos: 1000,
  valorCentavos: null,
  arquivada: false,
}
const entrada = {
  id: 'l1',
  rev: 1,
  contaId: 'c1',
  valorCentavos: 500000,
  descricao: 'Salário',
  dataEfetiva: '2026-12-10',
  itens: [{ tipo: 'receita', valorCentavos: 500000 }],
}
const sugestao = { regraId: 'r1', nome: 'Reserva', contaDestinoId: 'c2', percentualCentesimos: 1000, valorCentavos: 50000, jaAgendada: false }
const andamento = { regraId: 'r1', nome: 'Reserva', contaOrigemId: 'c1', contaDestinoId: 'c2', moeda: 'BRL', confirmadoCentavos: 50000, agendadoCentavos: 700, acumuladoCentavos: 90000 }

const moeda = (centavos: number) => formatarMoeda(centavos).replace(/\s/g, ' ')
const pagina = (...itens: unknown[]) => ({ corpo: { itens, proximo: null } })
const enviada = (rota: string) => enviadas.find((requisicao) => requisicao.rota === rota)?.corpo

function cadastrar(...regras: unknown[]) {
  responder('GET /api/contas', pagina(banco, { ...banco, id: 'c2', nome: 'Inter' }))
  for (const recurso of ['categorias', 'centros', 'projetos', 'contatos', 'tags']) responder(`GET /api/${recurso}`, pagina())
  responder('GET /api/transferencias', pagina(...regras))
  responder('GET /api/transferencias/acompanhamento', { corpo: regras.length ? [andamento] : [] })
  responder('POST /api/lancamentos', { corpo: entrada })
}

async function escolher(campo: string, opcao: string) {
  await userEvent.click(screen.getByRole('combobox', { name: campo }))
  await userEvent.click(await screen.findByRole('option', { name: opcao }))
}

async function lancarReceita() {
  await userEvent.keyboard('n')
  await userEvent.type(await screen.findByLabelText('Descrição'), 'Salário')
  await userEvent.type(screen.getByLabelText('Valor'), '500000')
  await escolher('Tipo', 'Receita')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))
}

test('nova entrada pergunta, transfere as regras marcadas e atualiza a tela', async () => {
  cadastrar(regra)
  responder('GET /api/lancamentos/l1/transferencias', { corpo: [sugestao, { ...sugestao, regraId: 'r2', nome: 'Viagem', percentualCentesimos: null, valorCentavos: 3000 }] })
  responder('POST /api/lancamentos/l1/transferencias', { corpo: { criadas: 1, confirmadas: 0 } })
  abrir('/transferencias')
  await screen.findByText('Reserva')
  await lancarReceita()

  expect(await screen.findByRole('dialog', { name: 'Transferir parte desta entrada?' })).toBeInTheDocument()
  expect(screen.getByText('Para Inter · 10%')).toBeInTheDocument()
  expect(screen.getByRole('button', { name: `Transferir ${formatarMoeda(53000)}` })).toBeEnabled()
  await userEvent.click(screen.getByRole('checkbox', { name: 'Viagem' }))
  const leituras = () => enviadas.filter(({ rota }) => rota === 'GET /api/transferencias/acompanhamento').length
  const antes = leituras()
  await userEvent.click(screen.getByRole('button', { name: `Transferir ${formatarMoeda(50000)}` }))
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  expect(enviada('POST /api/lancamentos/l1/transferencias')).toEqual({ regraIds: ['r1'] })
  await waitFor(() => expect(leituras()).toBeGreaterThan(antes))
})

test('agora não fecha sem transferir', async () => {
  cadastrar(regra)
  responder('GET /api/lancamentos/l1/transferencias', { corpo: [sugestao] })
  abrir('/transferencias')
  await screen.findByText('Reserva')
  await lancarReceita()
  await userEvent.click(await screen.findByRole('button', { name: 'Agora não' }))
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  expect(enviadas.some(({ rota }) => rota === 'POST /api/lancamentos/l1/transferencias')).toBe(false)
})

test('programar valida o percentual e envia centésimos', async () => {
  cadastrar()
  responder('POST /api/transferencias', { corpo: regra })
  abrir('/transferencias')
  expect(await screen.findByText('Nenhuma transferência programada')).toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Programar transferência' }))
  await userEvent.type(await screen.findByLabelText('Nome'), 'Reserva')
  await escolher('Quando entrar em', 'Banco')
  await escolher('Transferir para', 'Inter')
  await userEvent.type(screen.getByLabelText('Percentual (%)'), '120')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))
  expect(await screen.findByText('Informe um percentual maior que zero e até 100')).toBeInTheDocument()
  await userEvent.clear(screen.getByLabelText('Percentual (%)'))
  await userEvent.type(screen.getByLabelText('Percentual (%)'), '12,5')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))
  await waitFor(() =>
    expect(enviada('POST /api/transferencias')).toEqual({
      nome: 'Reserva',
      contaOrigemId: 'c1',
      contaDestinoId: 'c2',
      tipo: 'percentual',
      percentualCentesimos: 1250,
      valorCentavos: null,
      arquivada: false,
    }),
  )
})

test('visão geral mostra o transferido e o agendado do período', async () => {
  cadastrar(regra)
  responder('GET /api/preferencias', { corpo: { ...preferencias, painel: ['transferencias'] } })
  abrir('/?mes=2020-02')
  expect(await screen.findByText(`${moeda(50000)} transferido no mês`)).toBeInTheDocument()
  expect(screen.getByText(`${moeda(700)} agendado no mês`)).toBeInTheDocument()
  expect(screen.getByRole('link', { name: 'Ver Transferências programadas' })).toHaveAttribute('href', '/transferencias?mes=2020-02')
  expect(enviadas.find(({ rota }) => rota === 'GET /api/transferencias/acompanhamento')?.consulta).toBe('?de=2020-02-01&ate=2020-02-29')
})
