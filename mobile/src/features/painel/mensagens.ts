import { z } from 'zod'
import { ErroApi, mensagemDe } from '@/lib/api'

const mensagem = z.discriminatedUnion('tipo', [
  z.object({ id: z.number(), tipo: z.literal('acesso'), usado: z.string().optional() }),
  z.object({
    id: z.number(),
    tipo: z.literal('entrar'),
    dados: z.object({ email: z.string(), senha: z.string(), codigoMfa: z.string().nullish() }),
  }),
  z.object({ id: z.number(), tipo: z.literal('trocarEspaco'), espacoId: z.string() }),
  z.object({ id: z.number(), tipo: z.literal('arquivo'), nome: z.string(), mime: z.string(), conteudo: z.string() }),
  z.object({ id: z.number(), tipo: z.literal('imprimir'), html: z.string() }),
  z.object({ id: z.number(), tipo: z.literal('copiar'), texto: z.string() }),
  z.object({ id: z.number(), tipo: z.literal('tema'), escolha: z.enum(['light', 'dark', 'system']).catch('system') }),
  z.object({ id: z.number(), tipo: z.enum(['sair', 'conferirEspaco', 'mudou', 'fechar', 'camera']) }),
])

type Mensagem = z.infer<typeof mensagem>
type Tipo = Mensagem['tipo']
export type Atendentes = { [T in Tipo]: (dados: Extract<Mensagem, { tipo: T }>) => unknown }
export type Resposta = { ok: true; valor?: unknown } | { ok: false; status: number; codigo: string; mensagem: string }

export async function atender(texto: string, atendentes: Atendentes): Promise<{ id: number; resposta: Resposta } | null> {
  const lida = mensagem.safeParse(lerJson(texto))
  if (!lida.success) return null
  const dados = lida.data
  try {
    const valor = await (atendentes[dados.tipo] as (dados: Mensagem) => unknown)(dados)
    return { id: dados.id, resposta: { ok: true, valor } }
  } catch (erro) {
    const conhecido = erro instanceof ErroApi
    return {
      id: dados.id,
      resposta: {
        ok: false,
        status: conhecido ? erro.status : 500,
        codigo: conhecido ? erro.codigo : 'erro_no_aparelho',
        mensagem: mensagemDe(erro),
      },
    }
  }
}

function lerJson(texto: string): unknown {
  try {
    return JSON.parse(texto)
  } catch {
    return null
  }
}
