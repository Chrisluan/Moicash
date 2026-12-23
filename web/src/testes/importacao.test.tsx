import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test, vi } from 'vitest'
import { Revisao } from '@/features/importacao/Revisao'
import { escolhaInicial, type Linha } from '@/features/importacao/useImportacao'
import { abrir, enviadas, perfil, prepararServidor, renderizar, responder } from '@/testes/apoio'

vi.setConfig({ testTimeout: 15000 })
prepararServidor()

function linha(numero: number, situacao: Linha['situacao'], descricao: string): Linha {
  const valida = situacao !== 'invalida'
  return {
    numero,
    situacao,
    data: '2026-12-05',
    descricao,
    valorCentavos: valida ? -1000 : null,
    avisos: valida ? [] : ['Valor ausente ou inválido'],
    dados: valida
      ? {
          numero,
          chave: `h:${numero}`,
          contaId: 'c1',
          dataPrevista: '2026-12-05',
          dataEfetiva: '2026-12-05',
          dataCompetencia: null,
          descricao,
          itens: [{ tipo: 'despesa', valorCentavos: -1000 }],
          contatoId: null,
          tagIds: [],
          observacao: null,
          lancamentoId: null,
        }
      : null,
    casamento: situacao === 'casada' ? { lancamentoId: 'l9', data: '2026-12-04', descricao: 'Conta de luz', confirmado: false } : null,
  }
}

const linhas = [linha(1, 'nova', 'Padaria'), linha(2, 'casada', 'ENEL'), linha(3, 'repetida', 'Pix'), linha(4, 'invalida', 'Ruim'), linha(5, 'nova', 'Taxa')]

function cadastrar() {
  responder('GET /api/contas', { corpo: { itens: [{ id: 'c1', rev: 1, nome: 'Banco', moeda: 'BRL', arquivada: false }], proximo: null } })
  responder('GET /api/cartoes', { corpo: { itens: [], proximo: null } })
  responder('GET /api/categorias', {
    corpo: { itens: [{ id: 'k1', rev: 1, nome: 'Mercado', tipo: 'despesa', paiId: null, arquivada: false }], proximo: null },
  })
}

test('revisão envia só o que foi escolhido, com categoria e ligação', async () => {
  cadastrar()
  responder('POST /api/importacoes', { corpo: { criados: 1, casados: 1, repetidos: 0 } })
  const terminar = vi.fn()
  renderizar(<Revisao linhas={linhas} aoVoltar={() => undefined} aoTerminar={terminar} />)
  expect(await screen.findByText(/Liga a “Conta de luz”, de 04\/12\/2026, e confirma/)).toBeInTheDocument()
  expect(screen.getByText('Valor ausente ou inválido')).toBeInTheDocument()
  await userEvent.click(screen.getByRole('combobox', { name: 'Categoria de Padaria, linha 1' }))
  await userEvent.click(await screen.findByRole('option', { name: 'Mercado' }))
  await userEvent.click(screen.getByRole('combobox', { name: 'Ação para Taxa, linha 5' }))
  await userEvent.click(await screen.findByRole('option', { name: 'Ignorar' }))
  await userEvent.click(screen.getByRole('button', { name: 'Importar 2' }))
  await waitFor(() => expect(terminar).toHaveBeenCalledWith({ criados: 1, casados: 1, repetidos: 0 }, expect.anything(), undefined, expect.anything()))
  expect(enviadas.find(({ rota }) => rota === 'POST /api/importacoes')?.corpo).toMatchObject({
    linhas: [
      { numero: 1, lancamentoId: null, itens: [{ categoriaId: 'k1', valorCentavos: -1000 }] },
      { numero: 2, lancamentoId: 'l9' },
    ],
  })
})

test('revisão filtra por situação e envia em lotes', async () => {
  cadastrar()
  responder('POST /api/importacoes', { corpo: { criados: 100, casados: 0, repetidos: 0 } })
  const muitas = Array.from({ length: 150 }, (_, posicao) => linha(posicao + 1, 'nova', `Compra ${posicao + 1}`))
  const terminar = vi.fn()
  renderizar(<Revisao linhas={[...muitas, linha(151, 'invalida', 'Ruim')]} aoVoltar={() => undefined} aoTerminar={terminar} />)
  expect(screen.getByText('Página 1 de 4')).toBeInTheDocument()
  await userEvent.click(screen.getByRole('combobox', { name: 'Mostrar' }))
  await userEvent.click(await screen.findByRole('option', { name: 'Com problema (1)' }))
  expect(within(screen.getByRole('list')).getAllByRole('listitem')).toHaveLength(1)
  await userEvent.click(screen.getByRole('button', { name: 'Importar 150' }))
  await waitFor(() => expect(terminar).toHaveBeenCalled())
  expect(enviadas.filter(({ rota }) => rota === 'POST /api/importacoes')).toHaveLength(2)
})

test('escolha inicial segue a situação', () => {
  expect(linhas.map(escolhaInicial)).toEqual(['criar', 'casar', 'ignorar', 'ignorar', 'criar'])
})

test('importar aparece só para quem pode editar', async () => {
  cadastrar()
  abrir('/importar')
  expect(await screen.findByRole('button', { name: 'Conferir arquivo' })).toBeDisabled()
  expect(screen.getByRole('button', { name: 'Baixar planilha modelo' })).toBeEnabled()
})

test('leitor não vê o formulário de importação', async () => {
  cadastrar()
  responder('GET /api/eu', { corpo: { ...perfil, acessos: { lancamentos: 'leitura' } } })
  abrir('/importar')
  expect(await screen.findByText('Sem permissão')).toBeInTheDocument()
})
