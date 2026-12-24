import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test, vi } from 'vitest'
import type { Esquemas } from '@/lib/api'
import { abrir, enviadas, espaco, perfil, prepararServidor, responder } from '@/testes/apoio'

vi.setConfig({ testTimeout: 15000 })
prepararServidor()

const enviada = (rota: string) => enviadas.find((requisicao) => requisicao.rota === rota)?.corpo
const contato = { id: 'c1', rev: 1, nome: 'Padaria', tipo: 'cliente', documento: null, email: null, telefone: null, endereco: null, arquivada: false }
const proposta: Esquemas['PropostaResumo'] = {
  id: 'p1',
  rev: 3,
  numero: 1,
  titulo: 'Site novo',
  contatoId: 'c1',
  contato: 'Padaria',
  data: '2026-12-01',
  validaAte: null,
  expirada: false,
  itens: [{ descricao: 'Horas', quantidade: '2.5', valorUnitarioCentavos: 10000 }],
  descontoCentavos: 0,
  totalCentavos: 25000,
  observacao: null,
  situacao: 'enviada',
  vendidaEm: null,
  lancamentoId: null,
  recebimento: null,
}

test('menu de negócio só aparece em espaço empresarial', async () => {
  responder('GET /api/propostas', { corpo: { itens: [], proximo: null } })
  abrir('/propostas')
  expect(await screen.findByText('Nenhuma proposta')).toBeInTheDocument()
  expect(screen.queryByRole('link', { name: 'Negócio' })).not.toBeInTheDocument()
})

test('espaço empresarial vê a DRE', async () => {
  responder('GET /api/eu', { corpo: { ...perfil, espacoAtual: { ...espaco, tipo: 'empresarial' } } })
  responder('GET /api/negocio/dre', {
    corpo: {
      meses: ['2026-12-01'],
      linhas: [
        { tipo: 'grupo', nome: 'Receita bruta', porMesCentavos: [500], totalCentavos: 500 },
        { tipo: 'resultado', nome: 'Resultado líquido', porMesCentavos: [500], totalCentavos: 500 },
      ],
    },
  })
  abrir('/negocio/dre')
  expect(await screen.findByText('Resultado líquido')).toBeInTheDocument()
  expect(screen.getByRole('link', { name: 'Negócio' })).toBeInTheDocument()
})

test('nova proposta envia itens com quantidade em texto', async () => {
  responder('GET /api/propostas', { corpo: { itens: [], proximo: null } })
  responder('GET /api/contatos', { corpo: { itens: [contato], proximo: null } })
  responder('POST /api/propostas', { corpo: proposta })
  responder('GET /api/propostas/p1', { corpo: proposta })
  abrir('/propostas')
  await userEvent.click(await screen.findByRole('button', { name: 'Nova proposta' }))
  await userEvent.type(await screen.findByLabelText('Título'), 'Site novo')
  await userEvent.click(screen.getByRole('combobox', { name: 'Cliente' }))
  await userEvent.click(await screen.findByRole('option', { name: 'Padaria' }))
  await userEvent.type(screen.getByLabelText('Descrição'), 'Horas')
  await userEvent.clear(screen.getByLabelText('Quantidade'))
  await userEvent.type(screen.getByLabelText('Quantidade'), '2,5')
  await userEvent.type(screen.getByLabelText('Valor unitário'), '10000')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))
  await waitFor(() =>
    expect(enviada('POST /api/propostas')).toMatchObject({
      contatoId: 'c1',
      itens: [{ descricao: 'Horas', quantidade: '2.5', valorUnitarioCentavos: 10000 }],
    }),
  )
})

test('registrar venda pede conta e parcelas', async () => {
  responder('GET /api/propostas/p1', { corpo: proposta })
  responder('GET /api/categorias', { corpo: { itens: [], proximo: null } })
  responder('GET /api/contas', {
    corpo: {
      itens: [{ id: 'b1', rev: 1, nome: 'Banco', tipo: 'corrente', moeda: 'BRL', saldoInicialCentavos: 0, saldoInicialData: '2026-01-01', incluirNoTotal: true, arquivada: false }],
      proximo: null,
    },
  })
  responder('POST /api/propostas/p1/vender', { corpo: { ...proposta, situacao: 'vendida' } })
  abrir('/propostas/p1')
  await userEvent.click(await screen.findByRole('button', { name: 'Registrar venda' }))
  await userEvent.click(await screen.findByRole('combobox', { name: 'Receber em' }))
  await userEvent.click(await screen.findByRole('option', { name: 'Banco' }))
  await userEvent.clear(screen.getByLabelText('Parcelas mensais'))
  await userEvent.type(screen.getByLabelText('Parcelas mensais'), '3')
  await userEvent.click(screen.getByRole('button', { name: 'Registrar venda' }))
  await waitFor(() => expect(enviada('POST /api/propostas/p1/vender')).toMatchObject({ contaId: 'b1', categoriaId: null, parcelas: 3 }))
})

test('contato busca os dados pelo CNPJ', async () => {
  responder('GET /api/contatos', { corpo: { itens: [], proximo: null } })
  for (const recurso of ['categorias', 'centros', 'projetos']) responder(`GET /api/${recurso}`, { corpo: { itens: [], proximo: null } })
  responder('GET /api/consultas/cnpj/00000000000191', {
    corpo: { nome: 'BANCO DO BRASIL SA', email: null, telefone: '6134939002', endereco: 'QUADRA SAUN' },
  })
  abrir('/cadastros/contatos')
  await userEvent.click(await screen.findByRole('button', { name: 'Adicionar contato' }))
  await userEvent.type(await screen.findByLabelText('CPF ou CNPJ'), '00.000.000/0001-91')
  await userEvent.click(await screen.findByRole('button', { name: 'Buscar dados do CNPJ' }))
  await waitFor(() => expect(screen.getByLabelText('Nome')).toHaveValue('BANCO DO BRASIL SA'))
  expect(screen.getByLabelText('Endereço ou CEP')).toHaveValue('QUADRA SAUN')
})
