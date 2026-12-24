import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test, vi } from 'vitest'
import type { Esquemas } from '@/lib/api'
import { formatarMoeda, hojeIso, limitesDoMes } from '@/lib/formatos'
import { abrir, enviadas, perfil, prepararServidor, responder } from '@/testes/apoio'

vi.setConfig({ testTimeout: 15000 })
prepararServidor()

const conta: Esquemas['ContaResumo'] = {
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
const mercado: Esquemas['CategoriaResumo'] = { id: 'k1', rev: 3, nome: 'Mercado', tipo: 'despesa', paiId: null, arquivada: false, carneLeao: null }
const lancamento: Esquemas['LancamentoResumo'] = {
  id: 'l1',
  rev: 7,
  contaId: 'c1',
  valorCentavos: -12345,
  dataPrevista: '2026-12-10',
  dataEfetiva: null,
  dataCompetencia: '2026-12-10',
  ordem: 0,
  descricao: 'Compra da semana',
  status: 'agendado',
  contatoId: null,
  formaPagamento: null,
  observacao: null,
  estornado: false,
  estornoDeId: null,
  serie: { id: 's1', seq: 2, tipo: 'parcelada', frequencia: 'mensal', parcelas: 3 },
  fatura: null,
  itens: [
    {
      tipo: 'despesa',
      valorCentavos: -12345,
      categoriaId: 'k1',
      centroId: null,
      projetoId: null,
      contaDestinoId: null,
      valorDestinoCentavos: null,
      conciliadoDestino: false,
    },
  ],
  tagIds: [],
  anexos: [{ id: 'a1', nome: 'recibo.pdf', tipoConteudo: 'application/pdf', tamanhoBytes: 2048 }],
}

const moeda = (centavos: number) => formatarMoeda(centavos).replace(/\s/g, ' ')
const pagina = (...itens: unknown[]) => ({ corpo: { itens, proximo: null } })
const enviada = (rota: string) => enviadas.find((requisicao) => requisicao.rota === rota)?.corpo

function cadastrar({ contas = [conta] }: { contas?: unknown[] } = {}) {
  responder('GET /api/contas', pagina(...contas))
  responder('GET /api/categorias', pagina(mercado))
  for (const recurso of ['centros', 'projetos', 'contatos', 'tags']) responder(`GET /api/${recurso}`, pagina())
}

async function escolher(campo: string, opcao: string) {
  await userEvent.click(screen.getByRole('combobox', { name: campo }))
  await userEvent.click(await screen.findByRole('option', { name: opcao }))
}

test('nova despesa parcelada digita centavos e envia valor negativo', async () => {
  cadastrar()
  responder('POST /api/lancamentos', { corpo: lancamento })
  abrir('/contas')
  await screen.findByRole('heading', { name: 'Contas' })
  await userEvent.keyboard('n')

  await userEvent.type(await screen.findByLabelText('Descrição'), 'Geladeira')
  await userEvent.type(screen.getByLabelText('Valor'), '123456')
  expect(screen.getByLabelText<HTMLInputElement>('Valor').value).toBe(formatarMoeda(123456))
  await escolher('Categoria', 'Mercado')
  await escolher('Repetição', 'Parcelado')
  await userEvent.type(await screen.findByLabelText('Parcelas'), '10')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))

  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  expect(enviada('POST /api/lancamentos')).toMatchObject({
    contaId: 'c1',
    descricao: 'Geladeira',
    dataPrevista: hojeIso(),
    dataEfetiva: null,
    itens: [{ tipo: 'despesa', valorCentavos: -123456, categoriaId: 'k1' }],
    recorrencia: { tipo: 'parcelada', frequencia: 'mensal', parcelas: 10 },
  })
})

test('transferência exige conta de destino', async () => {
  cadastrar({ contas: [conta, { ...conta, id: 'c2', nome: 'Carteira' }] })
  responder('POST /api/lancamentos', { corpo: lancamento })
  abrir('/contas')
  await screen.findByRole('heading', { name: 'Contas' })
  await userEvent.keyboard('n')

  await userEvent.type(await screen.findByLabelText('Descrição'), 'Saque')
  await userEvent.type(screen.getByLabelText('Valor'), '5000')
  await escolher('Tipo', 'Transferência')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))
  expect(await screen.findByText('Escolha a conta de destino')).toBeInTheDocument()
  await escolher('Conta de destino', 'Carteira')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))

  await waitFor(() =>
    expect(enviada('POST /api/lancamentos')).toMatchObject({
      contaId: 'c1',
      itens: [{ tipo: 'transferencia', valorCentavos: -5000, contaDestinoId: 'c2', valorDestinoCentavos: null }],
    }),
  )
})

test('sem conta cadastrada orienta a criar uma', async () => {
  cadastrar({ contas: [] })
  abrir()
  await screen.findByText('Nenhum dado por aqui')
  await userEvent.keyboard('n')
  expect(await screen.findByRole('link', { name: 'Ir para contas' })).toBeInTheDocument()
})

test('lista mostra sinal, parcela e exclui a série com escopo', async () => {
  cadastrar()
  responder('GET /api/lancamentos', pagina(lancamento))
  responder('DELETE /api/lancamentos/l1', {})
  abrir('/lancamentos?mes=2026-12')

  const linha = (await screen.findByText('Compra da semana')).closest('tr')!
  expect(within(linha).getByText(moeda(-12345))).toBeInTheDocument()
  expect(await within(linha).findByText('Mercado · 2/3')).toBeInTheDocument()
  await userEvent.click(within(linha).getByRole('button', { name: 'Ações de Compra da semana' }))
  await userEvent.click(await screen.findByRole('menuitem', { name: 'Excluir' }))
  await escolher('Excluir', 'Este e os próximos')
  await userEvent.click(screen.getByRole('button', { name: 'Excluir' }))
  await waitFor(() => expect(enviadas.some(({ rota }) => rota === 'DELETE /api/lancamentos/l1')).toBe(true))
})

test('lote confirma os selecionados com a revisão de cada um', async () => {
  cadastrar()
  responder('GET /api/lancamentos', pagina(lancamento, { ...lancamento, id: 'l2', rev: 9, descricao: 'Aluguel' }))
  responder('POST /api/lancamentos/lote', {})
  abrir('/lancamentos?mes=2026-12')
  await userEvent.click(await screen.findByRole('checkbox', { name: 'Selecionar todos' }))
  await userEvent.click(within(screen.getByRole('toolbar')).getByRole('button', { name: 'Confirmar' }))
  await waitFor(() =>
    expect(enviada('POST /api/lancamentos/lote')).toEqual({
      acao: 'confirmar',
      alvos: [
        { id: 'l1', rev: 7 },
        { id: 'l2', rev: 9 },
      ],
    }),
  )
  await waitFor(() => expect(screen.queryByRole('toolbar')).not.toBeInTheDocument())
})

test('quem só lê não vê botões de alteração', async () => {
  cadastrar()
  responder('GET /api/eu', { corpo: { ...perfil, acessos: { lancamentos: 'leitura', cadastros: 'leitura' } } })
  responder('GET /api/lancamentos', pagina(lancamento))
  abrir('/lancamentos?mes=2026-12')
  await screen.findByText('Compra da semana')
  expect(screen.queryByRole('button', { name: 'Novo lançamento' })).not.toBeInTheDocument()
  expect(screen.queryByRole('checkbox')).not.toBeInTheDocument()
})

test('lista com falha permite tentar novamente', async () => {
  cadastrar()
  responder('GET /api/lancamentos', { status: 400, corpo: { codigo: 'filtro_invalido' } }, pagina())
  abrir('/lancamentos')
  await userEvent.click(await screen.findByRole('button', { name: 'Tentar novamente' }))
  expect(await screen.findByText('Nenhum lançamento')).toBeInTheDocument()
})

test('extrato mostra saldos e reordena dentro do dia', async () => {
  cadastrar()
  const linha = (id: string, descricao: string, saldo: number) => ({
    id,
    lancamentoId: id,
    rev: 1,
    data: '2026-12-10',
    dataOriginal: '2026-12-10',
    descricao,
    valorCentavos: -1000,
    status: 'confirmado',
    origem: true,
    cartaoId: null,
    saldoConfirmadoCentavos: saldo,
    saldoProjetadoCentavos: saldo,
  })
  responder('GET /api/contas/c1/extrato', {
    corpo: {
      saldoAnteriorConfirmadoCentavos: 5000,
      saldoAnteriorProjetadoCentavos: 5000,
      itens: [linha('a', 'Café', 4000), linha('b', 'Almoço', 3000)],
      proximo: null,
    },
  })
  responder('POST /api/lancamentos/reordenar', {})
  abrir('/contas/c1?mes=2026-12')
  expect(await screen.findByText(moeda(5000))).toBeInTheDocument()
  expect(screen.getByText(`Saldo ${moeda(3000)}`)).toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Ações de Almoço' }))
  await userEvent.click(await screen.findByRole('menuitem', { name: 'Subir no dia' }))
  await waitFor(() => expect(enviada('POST /api/lancamentos/reordenar')).toEqual({ ids: ['b', 'a'] }))
})

test('conta nova aceita saldo inicial negativo', async () => {
  cadastrar({ contas: [] })
  responder('GET /api/contas/saldos', { corpo: { ate: '2026-12-31', contas: [], totais: [] } })
  responder('POST /api/contas', { corpo: conta })
  abrir('/contas')
  await userEvent.click(await screen.findByRole('button', { name: 'Adicionar conta' }))
  await userEvent.type(screen.getByLabelText('Nome'), 'Cheque especial')
  await userEvent.type(screen.getByLabelText('Saldo inicial'), '2500-')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))
  await waitFor(() =>
    expect(enviada('POST /api/contas')).toMatchObject({ nome: 'Cheque especial', saldoInicialCentavos: -2500, moeda: 'BRL' }),
  )
})

test('cadastro em uso mostra o motivo da recusa', async () => {
  cadastrar()
  responder('DELETE /api/categorias/k1', { status: 409, corpo: { codigo: 'em_uso', title: 'Cadastro em uso' } })
  abrir('/cadastros/categorias')
  await userEvent.click(await screen.findByRole('button', { name: 'Ações de Mercado' }))
  await userEvent.click(await screen.findByRole('menuitem', { name: 'Excluir' }))
  expect(await screen.findByText('Cadastro em uso')).toBeInTheDocument()
})

test('limites do mês respeitam ano bissexto', () => {
  expect(limitesDoMes('2028-02')).toEqual({ de: '2028-02-01', ate: '2028-02-29' })
})

test('anexos do lançamento aparecem e podem ser excluídos', async () => {
  cadastrar()
  responder('GET /api/lancamentos', pagina(lancamento))
  responder('DELETE /api/anexos/a1', {})
  abrir('/lancamentos?mes=2026-12')
  await userEvent.click(await screen.findByRole('button', { name: 'Ver anexos de Compra da semana' }))
  const janela = within(await screen.findByRole('dialog', { name: 'Anexos' }))
  expect(janela.getByText('2 KB')).toBeInTheDocument()
  expect(janela.getByLabelText('Enviar arquivo')).toBeEnabled()
  await userEvent.click(janela.getByRole('button', { name: 'Excluir recibo.pdf' }))
  await waitFor(() => expect(enviadas.map(({ rota }) => rota)).toContain('DELETE /api/anexos/a1'))
})
