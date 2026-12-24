import { fireEvent, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test, vi } from 'vitest'
import { formatarData, formatarMoeda, hojeIso } from '@/lib/formatos'
import { abrir, enviadas, prepararServidor, responder } from '@/testes/apoio'

vi.setConfig({ testTimeout: 15000 })
prepararServidor()

const pagina = (...itens: unknown[]) => ({ corpo: { itens, proximo: null } })
const conta = { id: 'c1', rev: 1, nome: 'Banco', tipo: 'corrente', moeda: 'BRL', incluirNoTotal: true, arquivada: false }
const enviada = (rota: string) => enviadas.find((requisicao) => requisicao.rota === rota)?.corpo

test('administrador fecha o caixa até uma data', async () => {
  responder('GET /api/contas', pagina(conta))
  responder('GET /api/contas/saldos', { corpo: { ate: '2026-12-31', contas: [], totais: [] } })
  responder('GET /api/fechamento', { corpo: { ate: null, alteradoEm: null } })
  responder('PUT /api/fechamento', { corpo: { ate: '2026-11-30', alteradoEm: '2026-12-01T00:00:00Z' } })
  abrir('/contas')
  await userEvent.click(await screen.findByRole('button', { name: 'Fechar caixa' }))
  responder('GET /api/fechamento', { corpo: { ate: '2026-11-30', alteradoEm: '2026-12-01T00:00:00Z' } })
  fireEvent.change(await screen.findByLabelText('Fechar até'), { target: { value: '2026-11-30' } })
  await userEvent.click(screen.getByRole('button', { name: 'Fechar caixa' }))
  await waitFor(() => expect(enviada('PUT /api/fechamento')).toEqual({ ate: '2026-11-30' }))
  expect(await screen.findByRole('button', { name: 'Mudar fechamento' })).toBeInTheDocument()
})

test('conciliação soma os marcados e mostra quando confere', async () => {
  responder('GET /api/contas', pagina(conta))
  responder('GET /api/contas/c1/conciliacao', {
    corpo: {
      saldoConciliadoCentavos: 10000,
      temMais: false,
      itens: [
        { lancamentoId: 'l1', rev: 4, data: '2026-12-01', descricao: 'Mercado', valorCentavos: -2500 },
        { lancamentoId: 'l2', rev: 5, data: '2026-12-02', descricao: 'Pix', valorCentavos: 700 },
      ],
    },
  })
  responder('POST /api/contas/c1/conciliacao', { status: 204 })
  abrir('/contas/c1/conciliar')
  await userEvent.type(await screen.findByLabelText('Saldo do extrato'), '7500')
  expect(screen.queryByText('Confere')).not.toBeInTheDocument()
  await userEvent.click(screen.getByRole('checkbox', { name: 'Mercado' }))
  expect(screen.getByText('Confere')).toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Conciliar 1' }))
  await waitFor(() => expect(enviada('POST /api/contas/c1/conciliacao')).toEqual({ alvos: [{ id: 'l1', rev: 4 }] }))
})

test('valor digitado com o cursor no meio continua entrando pelo fim', async () => {
  responder('GET /api/contas', pagina(conta))
  responder('GET /api/contas/c1/conciliacao', { corpo: { saldoConciliadoCentavos: 0, temMais: false, itens: [] } })
  abrir('/contas/c1/conciliar')
  const campo = await screen.findByLabelText<HTMLInputElement>('Saldo do extrato')
  await userEvent.click(campo)
  campo.setSelectionRange(3, 3)
  fireEvent.select(campo)
  await userEvent.keyboard('50')
  expect(campo).toHaveValue(formatarMoeda(50))
})

test('filtro salvo é aplicado e o calendário abre o dia', async () => {
  const hoje = hojeIso()
  const vazia = pagina()
  for (const recurso of ['categorias', 'centros', 'projetos', 'contatos', 'tags']) responder(`GET /api/${recurso}`, vazia)
  responder('GET /api/lancamentos', vazia)
  responder('GET /api/filtros', pagina({ id: 'f1', rev: 1, nome: 'Só despesas', consulta: 'tipo=despesa', arquivada: false }))
  responder('GET /api/relatorios/fluxo-diario', {
    corpo: {
      moeda: 'BRL',
      hoje,
      minimoCentavos: 0,
      saldoInicialCentavos: 0,
      saldoFinalCentavos: 500,
      dias: [{ data: hoje, movimentoCentavos: 500, saldoCentavos: 500 }],
    },
  })
  abrir('/lancamentos')
  await userEvent.click(await screen.findByRole('button', { name: 'Filtros salvos' }))
  await userEvent.click(await screen.findByRole('menuitem', { name: 'Só despesas' }))
  await waitFor(() => expect(enviadas.some(({ rota, consulta }) => rota === 'GET /api/lancamentos' && consulta.includes('Tipo=despesa'))).toBe(true))
  await userEvent.click(screen.getByRole('button', { name: 'Calendário' }))
  await userEvent.click(await screen.findByRole('button', { name: new RegExp(`^${formatarData(hoje)}, movimento`) }))
  await waitFor(() =>
    expect(enviadas.some(({ rota, consulta }) => rota === 'GET /api/lancamentos' && consulta.includes(`De=${hoje}&Ate=${hoje}`))).toBe(true),
  )
})
