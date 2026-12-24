import type { ReactNode } from 'react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { beforeEach, vi } from 'vitest'
import { Toaster } from '@/components/ui/sonner'
import { TooltipProvider } from '@/components/ui/tooltip'
import type { Esquemas } from '@/lib/api'
import { rotas } from '@/rotas'

type Resposta = { status?: number; corpo?: unknown }

const respostas = new Map<string, Resposta[]>()
export const enviadas: { rota: string; consulta: string; corpo: unknown; app: string | null }[] = []

export const espaco = { id: '1', nome: 'Casa', tipo: 'pessoal', papel: 'dono' } as const
export const perfil: Esquemas['Perfil'] = {
  usuarioId: 'u1',
  nome: 'Ana',
  email: 'ana@teste.com',
  emailConfirmado: true,
  mfaAtivo: false,
  administrador: false,
  espacoAtual: espaco,
  acessos: { lancamentos: 'escrita', cadastros: 'escrita', metas: 'escrita', relatorios: 'escrita', investimentos: 'escrita' },
  espacos: [espaco],
}
export const preferencias: Esquemas['PreferenciasResumo'] = {
  rev: 0,
  painel: ['saldos', 'pendencias', 'faturas', 'metas', 'evolucao', 'categorias', 'ganhos', 'transferencias'],
  avisarVencimentos: true,
  avisarPorEmail: false,
  antecedenciaDias: 1,
  hora: 8,
}
export const semSessao = { status: 401, corpo: { codigo: 'nao_autenticado' } }

export function responder(rota: string, ...lista: Resposta[]) {
  respostas.set(rota, lista)
}

async function buscar(entrada: RequestInfo | URL) {
  const requisicao = entrada as Request
  const { pathname, search } = new URL(requisicao.url)
  const rota = `${requisicao.method} ${pathname}`
  const texto = requisicao.headers.get('Content-Type') === 'application/json' ? await requisicao.text() : ''
  enviadas.push({ rota, consulta: search, corpo: texto ? JSON.parse(texto) : null, app: requisicao.headers.get('X-App') })
  const lista = respostas.get(rota) ?? [{ status: 404, corpo: { codigo: 'nao_encontrado' } }]
  const { status = 200, corpo } = lista.length > 1 ? lista.shift()! : lista[0]
  const vazio = corpo === undefined
  return new Response(vazio ? null : JSON.stringify(corpo), {
    status: vazio ? 204 : status,
    headers: { 'Content-Type': 'application/json' },
  })
}

export function renderizar(conteudo: ReactNode) {
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <TooltipProvider>
        {conteudo}
        <Toaster />
      </TooltipProvider>
    </QueryClientProvider>,
  )
}

export function abrir(caminho = '/') {
  const router = createMemoryRouter(rotas, { initialEntries: [caminho] })
  renderizar(<RouterProvider router={router} />)
  return router
}

export function prepararServidor() {
  beforeEach(() => {
    respostas.clear()
    enviadas.length = 0
    responder('GET /api/eu', { corpo: perfil })
    responder('GET /api/preferencias', { corpo: preferencias })
    responder('GET /api/notificacoes', { corpo: { itens: [], naoLidas: 0, proximo: null } })
    responder('GET /api/contas', { corpo: { itens: [], proximo: null } })
    vi.stubGlobal('fetch', buscar)
  })
}
