import { z } from 'zod'
import type { components } from '@/lib/api.gen'

export type Esquemas = components['schemas']
export type Pedir = <T>(metodo: 'GET' | 'POST', caminho: string, corpo?: unknown) => Promise<T>

type Renovacao = { servidor: string; refresh: string; aoRenovar: (refresh: string) => Promise<void> }

const LIMITE_MS = 30_000

const problema = z.object({ codigo: z.string(), title: z.string().nullish() })

const mensagensPadrao: Record<string, string> = {
  requisicao_invalida: 'Confira os dados informados',
  nao_autenticado: 'Entre para continuar',
  muitas_tentativas: 'Muitas tentativas. Aguarde um minuto',
}

export class ErroApi extends Error {
  readonly status: number
  readonly codigo: string

  constructor(status: number, codigo: string, mensagem: string) {
    super(mensagem)
    this.status = status
    this.codigo = codigo
  }
}

export function mensagemDe(erro: unknown) {
  if (erro instanceof ErroApi) return erro.message
  return `Falha neste aparelho: ${erro instanceof Error ? erro.message : String(erro)}`
}

export async function chamar<T>(url: string, metodo: string, corpo?: unknown, acesso?: string): Promise<T> {
  const controle = new AbortController()
  const limite = setTimeout(() => controle.abort(), LIMITE_MS)
  try {
    const { ok, status, texto } = await buscar(url, {
      method: metodo,
      signal: controle.signal,
      credentials: 'omit',
      headers: {
        'X-App': 'mobile',
        ...(corpo === undefined ? {} : { 'Content-Type': 'application/json' }),
        ...(acesso ? { Authorization: `Bearer ${acesso}` } : {}),
      },
      body: corpo === undefined ? undefined : JSON.stringify(corpo),
    })
    if (!ok) throw erroDe(status, texto)
    return (texto ? lerJson(texto, status) : undefined) as T
  } finally {
    clearTimeout(limite)
  }
}

export function criarCliente({ servidor, refresh, aoRenovar }: Renovacao, acessoInicial?: string): Pedir {
  let atual = refresh
  let acesso = acessoInicial
  let renovacao: Promise<void> | undefined

  const renovar = () => {
    renovacao ??= chamar<Esquemas['TokensMobile']>(`${servidor}/api/auth/mobile/renovar`, 'POST', { refreshToken: atual })
      .then(async (tokens) => {
        atual = tokens.refreshToken
        acesso = tokens.accessToken
        await aoRenovar(atual)
      })
      .finally(() => {
        renovacao = undefined
      })
    return renovacao
  }

  return async <T>(metodo: string, caminho: string, corpo?: unknown) => {
    if (!acesso) await renovar()
    const usado = acesso
    try {
      return await chamar<T>(servidor + caminho, metodo, corpo, usado)
    } catch (erro) {
      if (!(erro instanceof ErroApi) || erro.status !== 401) throw erro
      if (acesso === usado) await renovar()
      return chamar<T>(servidor + caminho, metodo, corpo, acesso)
    }
  }
}

async function buscar(url: string, opcoes: RequestInit) {
  try {
    const resposta = await fetch(url, opcoes)
    return { ok: resposta.ok, status: resposta.status, texto: await resposta.text() }
  } catch {
    throw new ErroApi(0, 'sem_conexao', 'Sem conexão com o servidor')
  }
}

function lerJson(texto: string, status: number): unknown {
  try {
    return JSON.parse(texto)
  } catch {
    throw new ErroApi(status, 'resposta_invalida', 'Este endereço não respondeu como o servidor do Financas')
  }
}

function erroDe(status: number, texto: string) {
  let corpo: unknown
  try {
    corpo = JSON.parse(texto)
  } catch {
    corpo = null
  }
  const lido = problema.safeParse(corpo)
  const codigo = lido.success ? lido.data.codigo : status === 401 ? 'nao_autenticado' : 'erro_interno'
  const titulo = lido.success ? lido.data.title : null
  return new ErroApi(status, codigo, mensagensPadrao[codigo] ?? titulo ?? 'Não foi possível concluir. Tente novamente')
}
