import createClient from 'openapi-fetch'
import { z } from 'zod'
import type { components, paths } from '@/lib/api.gen'

export type Esquemas = components['schemas']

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

export const api = createClient<paths>({
  baseUrl: window.location.origin,
  headers: { 'X-App': 'web' },
  fetch: (requisicao) => globalThis.fetch(requisicao),
})

export async function exigir<T>(chamada: Promise<{ data?: T; error?: unknown; response: Response }>): Promise<T> {
  const { data, error, response } = await chamada
  if (response.ok) return data as T
  const lido = problema.safeParse(error)
  const codigo = lido.success ? lido.data.codigo : 'erro_interno'
  const titulo = lido.success ? lido.data.title : null
  throw new ErroApi(response.status, codigo, mensagensPadrao[codigo] ?? titulo ?? 'Não foi possível concluir. Tente novamente')
}

export function mensagemDe(erro: unknown) {
  return erro instanceof ErroApi ? erro.message : 'Sem conexão com o servidor. Tente novamente'
}
