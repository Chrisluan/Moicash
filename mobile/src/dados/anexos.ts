import { type Banco, transacao } from '@/dados/banco'
import { ErroApi, Multiparte, type Pedir } from '@/lib/api'
import { novoId } from '@/lib/ids'

export type Arquivo = { nome: string; tipo: string; conteudo: Uint8Array }
export type AnexoLocal = { id: string; lancamento_id: string; nome: string; tipo: string; estado: 'pendente' | 'erro'; mensagem: string | null }

export const TAMANHO_MAXIMO = 10 * 1024 * 1024
export const MAXIMO_POR_LANCAMENTO = 10

const colunas = 'id, lancamento_id, nome, tipo, estado, mensagem'

export async function guardarAnexos(banco: Banco, lancamentoId: string, arquivos: Arquivo[]) {
  for (const { nome, tipo, conteudo } of arquivos) {
    await banco.runAsync('INSERT INTO anexo (id, lancamento_id, nome, tipo, conteudo) VALUES (?, ?, ?, ?, ?)', [
      novoId(),
      lancamentoId,
      nome,
      tipo,
      conteudo,
    ])
  }
}

export function anexar(banco: Banco, lancamentoId: string, arquivo: Arquivo) {
  return transacao(banco, () => guardarAnexos(banco, lancamentoId, [arquivo]))
}

export function listarAnexos(banco: Banco, lancamentoId: string) {
  return banco.getAllAsync<AnexoLocal>(`SELECT ${colunas} FROM anexo WHERE lancamento_id = ? ORDER BY id`, [lancamentoId])
}

export function listarAnexosParaEnviar(banco: Banco) {
  return banco.getAllAsync<AnexoLocal>(`SELECT ${colunas} FROM anexo ORDER BY estado = 'pendente', id`, [])
}

export async function lerConteudo(banco: Banco, id: string) {
  return (await banco.getFirstAsync<{ conteudo: Uint8Array }>('SELECT conteudo FROM anexo WHERE id = ?', [id]))?.conteudo
}

export function removerAnexo(banco: Banco, id: string) {
  return transacao(banco, () => banco.runAsync('DELETE FROM anexo WHERE id = ?', [id]))
}

export async function enviarAnexos(banco: Banco, pedir: Pedir, aoMudar: () => void) {
  const prontos = await banco.getAllAsync<AnexoLocal>(
    `SELECT ${colunas} FROM anexo a WHERE estado = 'pendente'
     AND EXISTS (SELECT 1 FROM registro r WHERE r.entidade = 'lancamento' AND r.id = a.lancamento_id AND r.servidor IS NOT NULL)
     AND NOT EXISTS (SELECT 1 FROM outbox o WHERE o.entidade = 'lancamento' AND o.id = a.lancamento_id)
     ORDER BY id`,
    [],
  )
  for (const { id, lancamento_id, nome, tipo } of prontos) {
    const conteudo = await lerConteudo(banco, id)
    if (!conteudo) continue
    try {
      await pedir('POST', `/api/lancamentos/${lancamento_id}/anexos`, new Multiparte({ anexoId: id }, { nome, tipo, conteudo }))
      await removerAnexo(banco, id)
    } catch (erro) {
      if (!recusado(erro)) throw erro
      if (erro.codigo === 'duplicado') await removerAnexo(banco, id)
      else await banco.runAsync("UPDATE anexo SET estado = 'erro', mensagem = ? WHERE id = ?", [erro.message, id])
    }
    aoMudar()
  }
}

export function recusado(erro: unknown): erro is ErroApi {
  return erro instanceof ErroApi && erro.status >= 400 && erro.status < 500 && ![401, 408, 429].includes(erro.status)
}
