import { recusado } from '@/dados/anexos'
import type { Banco } from '@/dados/banco'
import type { Lancamento } from '@/dados/registros'
import type { Esquemas, Pedir } from '@/lib/api'

export type Sugestao = Esquemas['SugestaoTransferencia']
export type Pergunta = { lancamento: Lancamento; sugestoes: Sugestao[]; mensagem: string | null }

type LinhaBanco = { lancamento_id: string; sugestoes: string | null; resposta: string | null; mensagem: string | null }

const enviado = `
EXISTS (SELECT 1 FROM registro r WHERE r.entidade = 'lancamento' AND r.id = p.lancamento_id AND r.servidor IS NOT NULL)
AND NOT EXISTS (SELECT 1 FROM outbox o WHERE o.entidade = 'lancamento' AND o.id = p.lancamento_id)`

export function perguntar(banco: Banco, lancamentoId: string) {
  return banco.runAsync('INSERT OR REPLACE INTO pergunta (lancamento_id) VALUES (?)', [lancamentoId]).then(() => undefined)
}

export async function proximaPergunta(banco: Banco): Promise<Pergunta | null> {
  const linha = await banco.getFirstAsync<LinhaBanco & { dados: string }>(
    `SELECT p.*, r.dados FROM pergunta p JOIN registro r ON r.entidade = 'lancamento' AND r.id = p.lancamento_id
     WHERE p.sugestoes IS NOT NULL AND p.resposta IS NULL AND r.dados IS NOT NULL ORDER BY p.lancamento_id LIMIT 1`,
    [],
  )
  return linha ? { lancamento: JSON.parse(linha.dados), sugestoes: JSON.parse(linha.sugestoes!), mensagem: linha.mensagem } : null
}

export function responder(banco: Banco, lancamentoId: string, regraIds: string[]) {
  return regraIds.length === 0
    ? banco.runAsync('DELETE FROM pergunta WHERE lancamento_id = ?', [lancamentoId])
    : banco.runAsync('UPDATE pergunta SET resposta = ?, mensagem = NULL WHERE lancamento_id = ?', [JSON.stringify(regraIds), lancamentoId])
}

export async function enviarRespostas(banco: Banco, pedir: Pedir) {
  const respondidas = await banco.getAllAsync<LinhaBanco>(`SELECT * FROM pergunta p WHERE resposta IS NOT NULL AND ${enviado}`, [])
  for (const { lancamento_id, resposta } of respondidas) {
    try {
      await pedir('POST', `/api/lancamentos/${lancamento_id}/transferencias`, { regraIds: JSON.parse(resposta!) })
      await banco.runAsync('DELETE FROM pergunta WHERE lancamento_id = ?', [lancamento_id])
    } catch (erro) {
      if (!recusado(erro)) throw erro
      await banco.runAsync('UPDATE pergunta SET resposta = NULL, mensagem = ? WHERE lancamento_id = ?', [erro.message, lancamento_id])
    }
  }
}

export async function atualizarPerguntas(banco: Banco, pedir: Pedir) {
  const novas = await banco.getAllAsync<LinhaBanco>(`SELECT * FROM pergunta p WHERE sugestoes IS NULL AND resposta IS NULL AND ${enviado}`, [])
  for (const { lancamento_id } of novas) {
    let sugestoes: Sugestao[] = []
    try {
      sugestoes = await pedir<Sugestao[]>('GET', `/api/lancamentos/${lancamento_id}/transferencias`)
    } catch (erro) {
      if (!recusado(erro)) throw erro
    }
    if (sugestoes.length === 0) await banco.runAsync('DELETE FROM pergunta WHERE lancamento_id = ?', [lancamento_id])
    else await banco.runAsync('UPDATE pergunta SET sugestoes = ? WHERE lancamento_id = ?', [JSON.stringify(sugestoes), lancamento_id])
  }
}
