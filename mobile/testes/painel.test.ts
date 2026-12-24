import { expect, test, vi } from 'vitest'
import { type Atendentes, atender } from '@/features/painel/mensagens'
import { pagina } from '@/features/painel/pagina'
import { criarCliente, ErroApi } from '@/lib/api'

const ORIGEM = 'https://moicash.teste'

function abrirPagina(responderCom: (mensagem: Record<string, unknown>) => unknown, respostas: Response[], origem = ORIGEM, readyState = 'loading') {
  const mensagens: Record<string, unknown>[] = []
  const pedidos: Request[] = []
  const recarregar = vi.fn()
  const janela: Record<string, any> = {
    fetch: async (pedido: Request) => {
      pedidos.push(pedido)
      return respostas.shift()!
    },
    ReactNativeWebView: {
      postMessage: (texto: string) => {
        const mensagem = JSON.parse(texto)
        mensagens.push(mensagem)
        const resposta = responderCom(mensagem)
        if (resposta) queueMicrotask(() => janela.moicashApp.responder(mensagem.id, resposta))
      },
    },
  }
  const ouvintes: Record<string, (evento: unknown) => void> = {}
  const documento = { readyState, addEventListener: (nome: string, ouvinte: (evento: unknown) => void) => (ouvintes[nome] = ouvinte) }
  const enderecos = Object.assign(URL, { createObjectURL: () => 'blob:1', revokeObjectURL: () => undefined })
  const ancora = class {
    click() {}
  }
  new Function('window', 'location', 'document', 'navigator', 'HTMLAnchorElement', 'URL', pagina(ORIGEM))(
    janela,
    Object.assign(new URL(origem), { reload: recarregar }),
    documento,
    {},
    ancora,
    enderecos,
  )
  return { janela, mensagens, pedidos, recarregar, ouvintes }
}

const json = (corpo: unknown, status = 200) => new Response(JSON.stringify(corpo), { status })

test('a página usa a sessão do aplicativo e renova quando o servidor recusa', async () => {
  const { janela, pedidos, mensagens } = abrirPagina(
    ({ tipo, usado }) => tipo === 'acesso' && { ok: true, valor: usado === 'velho' ? 'novo' : 'velho' },
    [json({}, 401), json({ certo: true })],
  )
  const resposta = await janela.fetch(new Request(`${ORIGEM}/api/metas`, { method: 'POST', body: '{"a":1}' }))
  expect(await resposta.json()).toEqual({ certo: true })
  expect(pedidos.map((p) => p.headers.get('Authorization'))).toEqual(['Bearer velho', 'Bearer novo'])
  expect(await pedidos[1].text()).toBe('{"a":1}')
  expect(mensagens.at(-1)?.tipo).toBe('mudou')
})

test('o token não sai para outro endereço nem para página de fora', async () => {
  const { janela, pedidos, mensagens } = abrirPagina(() => null, [json({})])
  await janela.fetch('https://outro.teste/api/eu')
  expect(pedidos[0].headers.get('Authorization')).toBeNull()
  expect(mensagens).toEqual([])
  expect(abrirPagina(() => null, [], 'https://outro.teste').janela.moicashApp).toBeUndefined()
})

test('se entrar tarde, recarrega em vez de deixar a página sem sessão', () => {
  const { janela, recarregar } = abrirPagina(() => null, [], ORIGEM, 'interactive')
  expect(recarregar).toHaveBeenCalledOnce()
  expect(janela.moicashApp).toBeUndefined()
})

test('entrar e trocar de espaço passam pelo aplicativo', async () => {
  const { janela, pedidos } = abrirPagina(
    ({ tipo }) => (tipo === 'entrar' ? { ok: true } : { ok: false, status: 409, codigo: 'envios_pendentes', mensagem: 'Envie antes' }),
    [],
  )
  expect((await janela.fetch(new Request(`${ORIGEM}/api/auth/entrar`, { method: 'POST', body: '{"email":"a","senha":"b"}' }))).status).toBe(204)
  const recusa = await janela.fetch(new Request(`${ORIGEM}/api/espacos/1/selecionar`, { method: 'POST' }))
  expect(recusa.status).toBe(409)
  expect(await recusa.json()).toEqual({ codigo: 'envios_pendentes', title: 'Envie antes' })
  expect(pedidos).toEqual([])
})

test('falta de conexão vira falha de rede na página', async () => {
  const { janela } = abrirPagina(() => ({ ok: false, status: 0, codigo: 'sem_conexao', mensagem: 'Sem conexão' }), [])
  await expect(janela.fetch(`${ORIGEM}/api/eu`)).rejects.toThrow('Sem conexão')
})

test('a câmera é pedida uma vez, antes de abrir a escolha de arquivo', async () => {
  const { mensagens, ouvintes } = abrirPagina(() => ({ ok: true }), [])
  const campo = { type: 'file', accept: 'application/pdf,image/png', click: vi.fn() }
  const evento = { target: campo, preventDefault: vi.fn(), stopPropagation: vi.fn() }
  ouvintes.click(evento)
  await vi.waitFor(() => expect(campo.click).toHaveBeenCalledOnce())
  ouvintes.click(evento)
  expect(evento.preventDefault).toHaveBeenCalledOnce()
  expect(mensagens.map(({ tipo }) => tipo)).toEqual(['camera'])
})

test('mensagens desconhecidas são ignoradas e erros mantêm o código', async () => {
  const atendentes = {
    acesso: () => {
      throw new ErroApi(401, 'nao_autenticado', 'Entre para continuar')
    },
  } as unknown as Atendentes
  expect(await atender('x', atendentes)).toBeNull()
  expect(await atender('{"id":1,"tipo":"apagarTudo"}', atendentes)).toBeNull()
  expect(await atender('{"id":2,"tipo":"acesso"}', atendentes)).toEqual({
    id: 2,
    resposta: { ok: false, status: 401, codigo: 'nao_autenticado', mensagem: 'Entre para continuar' },
  })
})

test('pedidos simultâneos de acesso fazem uma só renovação', async () => {
  const buscar = vi.spyOn(globalThis, 'fetch').mockImplementation(async () => json({ accessToken: 'a2', refreshToken: 'r2', expiraEmSegundos: 900 }))
  const cliente = criarCliente({ servidor: ORIGEM, refresh: 'r1', aoRenovar: async () => undefined }, 'a1')
  expect(await cliente.acesso()).toBe('a1')
  expect(await Promise.all([cliente.acesso('a1'), cliente.acesso('a1')])).toEqual(['a2', 'a2'])
  expect(await cliente.acesso('a1')).toBe('a2')
  expect(buscar).toHaveBeenCalledTimes(1)
  buscar.mockRestore()
})
