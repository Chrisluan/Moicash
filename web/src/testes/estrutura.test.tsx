import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test } from 'vitest'
import { abrir, enviadas, espaco, perfil, prepararServidor, responder, semSessao } from '@/testes/apoio'

prepararServidor()

test('sem sessão leva para a entrada e volta após entrar com código', async () => {
  responder('GET /api/eu', semSessao, { corpo: perfil })
  responder('POST /api/auth/entrar', { status: 401, corpo: { codigo: 'mfa_necessario' } }, {})
  abrir()

  await userEvent.type(await screen.findByLabelText('E-mail'), 'ana@teste.com')
  await userEvent.type(screen.getByLabelText('Senha'), 'qualquer-senha')
  await userEvent.click(screen.getByRole('button', { name: 'Entrar' }))
  await userEvent.type(await screen.findByLabelText('Código de verificação'), '123456')
  await userEvent.click(screen.getByRole('button', { name: 'Entrar' }))

  expect(await screen.findByText('Nenhum dado por aqui')).toBeInTheDocument()
  const [, ultima] = enviadas.filter(({ rota }) => rota === 'POST /api/auth/entrar')
  expect(ultima).toMatchObject({ app: 'web', corpo: { email: 'ana@teste.com', codigoMfa: '123456' } })
})

test('entrada valida formato antes de enviar', async () => {
  responder('GET /api/eu', semSessao)
  abrir('/entrar')
  await userEvent.click(await screen.findByRole('button', { name: 'Entrar' }))
  expect(await screen.findByText('Informe um e-mail válido')).toBeInTheDocument()
  expect(enviadas.some(({ rota }) => rota.startsWith('POST'))).toBe(false)
})

test('mostra erro do servidor e recupera ao tentar novamente', async () => {
  responder('GET /api/eu', { status: 500, corpo: { codigo: 'erro_interno' } }, { corpo: perfil })
  abrir()
  await userEvent.click(await screen.findByRole('button', { name: 'Tentar novamente' }))
  expect(await screen.findByText('Nenhum dado por aqui')).toBeInTheDocument()
})

test('leitor não vê menus administrativos', async () => {
  responder('GET /api/eu', { corpo: { ...perfil, espacoAtual: { ...espaco, papel: 'leitor' } } })
  abrir()
  expect(await screen.findByRole('link', { name: 'Visão geral' })).toBeInTheDocument()
  expect(screen.queryByRole('link', { name: 'Membros' })).not.toBeInTheDocument()
})

test('convite criado mostra o link quando não há e-mail', async () => {
  const convite = { id: 'c1', email: 'bia@teste.com', papel: 'leitor', expiraEm: '2027-01-01T00:00:00Z' }
  responder('GET /api/membros', { corpo: { itens: [], proximo: null } })
  responder('GET /api/convites', { corpo: [] })
  responder('POST /api/convites', { corpo: { convite, token: 'segredo', emailEnviado: false } })
  abrir('/membros')
  await userEvent.click(await screen.findByRole('button', { name: 'Convidar' }))
  await userEvent.type(screen.getByLabelText('E-mail'), 'bia@teste.com')
  await userEvent.click(screen.getByRole('button', { name: 'Criar convite' }))
  const link = await screen.findByLabelText<HTMLInputElement>('Link do convite')
  expect(link.value).toMatch(/\/convite#segredo$/)
})

test('convite sem sessão preserva o destino', async () => {
  responder('GET /api/eu', semSessao, { corpo: perfil })
  responder('POST /api/auth/entrar', {})
  responder('POST /api/convites/aceitar', {})
  abrir('/convite#segredo')
  await userEvent.click(await screen.findByRole('link', { name: 'Entrar' }))
  await userEvent.type(await screen.findByLabelText('E-mail'), 'ana@teste.com')
  await userEvent.type(screen.getByLabelText('Senha'), 'qualquer-senha')
  await userEvent.click(screen.getByRole('button', { name: 'Entrar' }))
  await userEvent.click(await screen.findByRole('button', { name: 'Aceitar convite' }))
  expect(await screen.findByText('Nenhum dado por aqui')).toBeInTheDocument()
  expect(enviadas).toContainEqual({ rota: 'POST /api/convites/aceitar', consulta: '', corpo: { token: 'segredo' }, app: 'web' })
})

test('tecla N abre novo lançamento e Ctrl+N não', async () => {
  abrir()
  await screen.findByText('Nenhum dado por aqui')
  await userEvent.keyboard('{Control>}n{/Control}')
  expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  await userEvent.keyboard('n')
  expect(screen.getByRole('dialog', { name: 'Novo lançamento' })).toBeInTheDocument()
})

test('rota desconhecida mostra página não encontrada', async () => {
  abrir('/nao-existe')
  expect(await screen.findByText('Página não encontrada')).toBeInTheDocument()
})
