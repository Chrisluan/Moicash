import { DatabaseSync } from 'node:sqlite'
import { type Banco, preparar } from '@/dados/banco'
import type { DadosLancamento } from '@/dados/lancamentos'

export async function novoBanco() {
  const interno = new DatabaseSync(':memory:')
  const banco: Banco = {
    execAsync: async (sql) => interno.exec(sql),
    runAsync: async (sql, valores) => interno.prepare(sql).run(...(valores as string[])),
    getAllAsync: async <T>(sql: string, valores: unknown[]) => interno.prepare(sql).all(...(valores as string[])) as T[],
    getFirstAsync: async <T>(sql: string, valores: unknown[]) => (interno.prepare(sql).get(...(valores as string[])) as T) ?? null,
    withTransactionAsync: async (tarefa) => {
      interno.exec('BEGIN')
      try {
        await tarefa()
        interno.exec('COMMIT')
      } catch (erro) {
        interno.exec('ROLLBACK')
        throw erro
      }
    },
  }
  await preparar(banco)
  return banco
}

export function despesa(contaId: string, valorCentavos: number, descricao = 'Mercado', mudancas: Partial<DadosLancamento> = {}): DadosLancamento {
  return {
    contaId,
    descricao,
    dataPrevista: '2026-12-10',
    dataEfetiva: null,
    itens: [{ tipo: 'despesa', valorCentavos: -valorCentavos }],
    ...mudancas,
  }
}
