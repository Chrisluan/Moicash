import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test, vi } from 'vitest'
import { formatarMes } from '@/lib/formatos'
import { abrir, enviadas, perfil, prepararServidor, responder } from '@/testes/apoio'

const { baixar } = vi.hoisted(() => ({ baixar: vi.fn() }))
vi.mock('@/lib/baixar', () => ({ baixar }))
vi.setConfig({ testTimeout: 15000 })
prepararServidor()

function cadastrar() {
  baixar.mockClear()
  for (const recurso of ['categorias', 'cartoes', 'lancamentos']) responder(`GET /api/${recurso}`, { corpo: { itens: [], proximo: null } })
  responder('GET /api/copia', { corpo: 'zip' })
  responder('GET /api/lancamentos/exportar', { corpo: 'xlsx' })
}

async function escolher(campo: string, opcao: string) {
  await userEvent.click(screen.getByRole('combobox', { name: campo }))
  await userEvent.click(await screen.findByRole('option', { name: opcao }))
}

const consulta = (rota: string) => enviadas.findLast((requisicao) => requisicao.rota === rota)?.consulta

test('exportar pergunta entre a competência e todos os dados', async () => {
  cadastrar()
  abrir('/lancamentos?mes=2020-02&busca=luz')
  await userEvent.click(await screen.findByRole('button', { name: 'Exportar' }))
  expect(await screen.findByRole('combobox', { name: 'O que exportar' })).toHaveTextContent(`Somente ${formatarMes('2020-02')}`)
  await userEvent.click(screen.getByRole('button', { name: 'Exportar arquivo' }))
  await waitFor(() => expect(baixar).toHaveBeenCalledWith(expect.anything(), 'financas-2020-02.zip'))
  expect(consulta('GET /api/copia')).toBe('?de=2020-02-01&ate=2020-02-29')

  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  await userEvent.click(screen.getByRole('button', { name: 'Exportar' }))
  await escolher('O que exportar', 'Todos os dados')
  await userEvent.click(screen.getByRole('button', { name: 'Exportar arquivo' }))
  await waitFor(() => expect(baixar).toHaveBeenCalledWith(expect.anything(), expect.stringMatching(/^financas-completo-.*\.zip$/)))
  expect(consulta('GET /api/copia')).toBe('')
})

test('planilha de tudo tira o período e mantém os filtros', async () => {
  cadastrar()
  abrir('/lancamentos?mes=2020-02&busca=luz')
  await userEvent.click(await screen.findByRole('button', { name: 'Exportar' }))
  await escolher('O que exportar', 'Todos os dados')
  await escolher('Formato', 'Planilha (XLSX)')
  await userEvent.click(screen.getByRole('button', { name: 'Exportar arquivo' }))
  await waitFor(() => expect(baixar).toHaveBeenCalledTimes(1))
  expect(consulta('GET /api/lancamentos/exportar')).toBe('?Busca=luz&formato=xlsx')
})

test('quem não administra só exporta planilha', async () => {
  cadastrar()
  responder('GET /api/eu', { corpo: { ...perfil, espacoAtual: { ...perfil.espacoAtual, papel: 'editor' } } })
  abrir('/lancamentos')
  await userEvent.click(await screen.findByRole('button', { name: 'Exportar' }))
  await userEvent.click(await screen.findByRole('combobox', { name: 'Formato' }))
  expect(await screen.findByRole('option', { name: 'Planilha (XLSX)' })).toBeInTheDocument()
  expect(screen.queryByRole('option', { name: 'Cópia completa (ZIP)' })).not.toBeInTheDocument()
})

test('escolher uma cópia completa troca o formulário', async () => {
  cadastrar()
  abrir('/importar')
  await userEvent.upload(await screen.findByLabelText('Arquivo'), new File(['x'], 'financas.ZIP'))
  expect(screen.queryByRole('combobox', { name: 'Conta' })).not.toBeInTheDocument()
  expect(screen.getByRole('button', { name: 'Importar cópia completa' })).toBeEnabled()
})
