import { z } from 'zod'
import type { components } from '@/lib/api.gen'

export type Esquemas = components['schemas']
export type Pedir = <T>(metodo: 'GET' | 'POST', caminho: string, corpo?: unknown, formato?: Formato) => Promise<T>

export type Cliente = Pedir & { acesso: (usado?: string) => Promise<string> }

type Formato = 'json' | 'bytes'
type Renovacao = { servidor: string; refresh: string; aoRenovar: (refresh: string) => Promise<void> }

const LIMITE_MS = 30_000
const LIMITE_ARQUIVO_MS = 180_000

export class Multiparte {
  readonly tipo: string
  readonly bytes: Uint8Array<ArrayBuffer>

  constructor(campos: Record<string, string>, arquivo: { nome: string; tipo: string; conteudo: Uint8Array }) {
    const limite = `moicash-${campos.anexoId}`
    const nome = arquivo.nome.replace(/["\\\r\n]/g, '_')
    const inicio = Object.entries(campos)
      .map(([campo, valor]) => `--${limite}\r\nContent-Disposition: form-data; name="${campo}"\r\n\r\n${valor}\r\n`)
      .join('')
    const cabecalho = `--${limite}\r\nContent-Disposition: form-data; name="arquivo"; filename="${nome}"\r\nContent-Type: ${arquivo.tipo}\r\n\r\n`
    const partes = [new TextEncoder().encode(inicio + cabecalho), arquivo.conteudo, new TextEncoder().encode(`\r\n--${limite}--\r\n`)]
    this.tipo = `multipart/form-data; boundary=${limite}`
    this.bytes = new Uint8Array(partes.reduce((soma, parte) => soma + parte.length, 0))
    let posicao = 0
    for (const parte of partes) {
      this.bytes.set(parte, posicao)
      posicao += parte.length
    }
  }
}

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

export async function chamar<T>(url: string, metodo: string, corpo?: unknown, acesso?: string, formato: Formato = 'json'): Promise<T> {
  const controle = new AbortController()
  const arquivo = corpo instanceof Multiparte ? corpo : undefined
  const limite = setTimeout(() => controle.abort(), arquivo || formato === 'bytes' ? LIMITE_ARQUIVO_MS : LIMITE_MS)
  try {
    const { ok, status, texto, bytes } = await buscar(url, formato, {
      method: metodo,
      signal: controle.signal,
      credentials: 'omit',
      headers: {
        'X-App': 'mobile',
        ...(corpo === undefined ? {} : { 'Content-Type': arquivo?.tipo ?? 'application/json' }),
        ...(acesso ? { Authorization: `Bearer ${acesso}` } : {}),
      },
      body: arquivo?.bytes ?? (corpo === undefined ? undefined : JSON.stringify(corpo)),
    })
    if (!ok) throw erroDe(status, texto)
    if (bytes) return bytes as T
    return (texto ? lerJson(texto, status) : undefined) as T
  } finally {
    clearTimeout(limite)
  }
}

export function criarCliente({ servidor, refresh, aoRenovar }: Renovacao, acessoInicial?: string): Cliente {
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

  const pedir = async <T>(metodo: string, caminho: string, corpo?: unknown, formato?: Formato) => {
    if (!acesso) await renovar()
    const usado = acesso
    try {
      return await chamar<T>(servidor + caminho, metodo, corpo, usado, formato)
    } catch (erro) {
      if (!(erro instanceof ErroApi) || erro.status !== 401) throw erro
      if (acesso === usado) await renovar()
      return chamar<T>(servidor + caminho, metodo, corpo, acesso, formato)
    }
  }

  return Object.assign(pedir, {
    acesso: async (usado?: string) => {
      if (!acesso || acesso === usado) await renovar()
      return acesso!
    },
  })
}

async function buscar(url: string, formato: Formato, opcoes: RequestInit) {
  try {
    const resposta = await fetch(url, opcoes)
    const { ok, status } = resposta
    if (ok && formato === 'bytes') return { ok, status, texto: '', bytes: new Uint8Array(await resposta.arrayBuffer()) }
    return { ok, status, texto: await resposta.text() }
  } catch {
    throw new ErroApi(0, 'sem_conexao', 'Sem conexão com o servidor')
  }
}

function lerJson(texto: string, status: number): unknown {
  try {
    return JSON.parse(texto)
  } catch {
    throw new ErroApi(status, 'resposta_invalida', 'O servidor não respondeu como esperado. Tente de novo em instantes')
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
