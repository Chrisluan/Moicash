import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test, vi } from 'vitest'
import { formatarDocumento } from '@/lib/formatos'
import { abrir, enviadas, perfil, prepararServidor, responder } from '@/testes/apoio'

vi.setConfig({ testTimeout: 15000 })
prepararServidor()

const enviada = (rota: string) => enviadas.find((requisicao) => requisicao.rota === rota)?.corpo
const plano = { id: 'p1', nome: 'Plus', precoCentavos: 0, lancamentosMes: 500, anexosMb: 75, usuariosExtras: 1, moedasExtras: 1, padrao: false }

test('conta mostra o uso do plano e exclui o cadastro com confirmação', async () => {
  responder('GET /api/plano', {
    corpo: {
      nome: 'Plus',
      precoCentavos: 0,
      venceEm: null,
      vencida: false,
      lancamentosMes: 500,
      anexosMb: 75,
      usuariosExtras: 1,
      moedasExtras: 1,
      uso: { lancamentos: 12, anexosBytes: 1048576, usuariosExtras: 0, moedasExtras: 1 },
    },
  })
  responder('GET /api/eu/sessoes', { corpo: [] })
  responder('POST /api/eu/excluir', { status: 204 })
  abrir('/conta')
  expect(await screen.findByText('12 de 500')).toBeInTheDocument()
  expect(screen.getByText('1 MB de 75 MB')).toBeInTheDocument()

  await userEvent.click(screen.getByRole('button', { name: 'Excluir minha conta' }))
  await userEvent.type(await screen.findByLabelText('Senha'), 'minha-senha')
  await userEvent.click(screen.getByRole('button', { name: 'Excluir definitivamente' }))
  expect(await screen.findByRole('alert')).toHaveTextContent('Digite EXCLUIR')
  expect(enviada('POST /api/eu/excluir')).toBeUndefined()
  await userEvent.type(screen.getByLabelText('Digite EXCLUIR para confirmar'), 'excluir')
  await userEvent.click(screen.getByRole('button', { name: 'Excluir definitivamente' }))
  await waitFor(() => expect(enviada('POST /api/eu/excluir')).toEqual({ senha: 'minha-senha', codigo: null }))
})

test('administração só aparece para o administrador', async () => {
  abrir('/administracao')
  expect(await screen.findByText(/não encontrada/i)).toBeInTheDocument()
  expect(enviadas.some(({ rota }) => rota.includes('/admin/'))).toBe(false)
})

test('administrador define o plano de um espaço', async () => {
  responder('GET /api/eu', { corpo: { ...perfil, administrador: true } })
  responder('GET /api/admin/planos', { corpo: [plano] })
  responder('GET /api/admin/espacos', {
    corpo: {
      itens: [{ id: 'e1', nome: 'Loja', tipo: 'empresarial', criadoEm: '2026-01-01T00:00:00Z', planoId: null, venceEm: null, membros: 2, lancamentos: 9, anexosBytes: 0 }],
      proximo: null,
    },
  })
  responder('PUT /api/admin/espacos/e1/assinatura', { status: 204 })
  abrir('/administracao')
  await userEvent.click(await screen.findByRole('button', { name: 'Plano de Loja' }))
  await userEvent.click(await screen.findByRole('combobox', { name: 'Plano' }))
  await userEvent.click(await screen.findByRole('option', { name: 'Plus' }))
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))
  await waitFor(() => expect(enviada('PUT /api/admin/espacos/e1/assinatura')).toEqual({ planoId: 'p1', venceEm: null }))
})

test('carnê-leão mostra a apuração e avisa quando falta a tabela', async () => {
  const mes = {
    mes: '2027-01-01',
    rendimentosCentavos: 600000,
    livroCaixaCentavos: 0,
    livroCaixaUsadoCentavos: 0,
    previdenciaCentavos: 0,
    pensaoCentavos: 0,
    dependentesCentavos: 0,
    deducoesCentavos: 0,
    simplificado: false,
    baseCentavos: 600000,
    impostoCentavos: null,
    livroCaixaASomarCentavos: 0,
  }
  responder('GET /api/carne-leao/2027', { corpo: { ano: 2027, dependentes: 0, codigoReceita: '0190', semCategorias: false, meses: [mes] } })
  abrir('/carne-leao?ano=2027')
  expect(await screen.findByText(/ainda não está no sistema/)).toBeInTheDocument()
  expect(screen.getAllByText(/6\.000,00/).length).toBeGreaterThan(0)
})

test('contas em outra moeda mostram o total em reais', async () => {
  responder('GET /api/fechamento', { corpo: { ate: null, alteradoEm: null } })
  responder('GET /api/contas/saldos', {
    corpo: {
      ate: '2026-12-31',
      contas: [],
      totais: [{ moeda: 'USD', confirmadoCentavos: 1000, projetadoCentavos: 1000 }],
      consolidado: { confirmadoCentavos: 5432, projetadoCentavos: 5432, semCotacao: [] },
    },
  })
  responder('GET /api/cambios', { corpo: [] })
  responder('PUT /api/cambios', { corpo: { id: 'x', moeda: 'USD', data: '2026-12-01', valor: '5.43' } })
  abrir('/contas')
  expect(await screen.findByText('Tudo em reais')).toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Cotações' }))
  await userEvent.type(await screen.findByLabelText('Valor em reais'), '5,43')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar cotação' }))
  await waitFor(() => expect(enviada('PUT /api/cambios')).toMatchObject({ moeda: 'USD', valor: '5.43' }))
})

test('documentos recebem pontuação', () => {
  expect(formatarDocumento('52998224725')).toBe('529.982.247-25')
  expect(formatarDocumento('12ABC34501DE35')).toBe('12.ABC.345/01DE-35')
})
