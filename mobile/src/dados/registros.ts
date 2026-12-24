import type { Banco } from '@/dados/banco'
import type { Esquemas } from '@/lib/api'

export type Lancamento = Esquemas['LancamentoResumo']
export type Mudanca = { entidade: string; id: string; rev: number; dados: unknown }

type Guardado = { rev: number; servidor: string | null }

export function dataDe(entidade: string, dados: unknown) {
  if (entidade !== 'lancamento' || !dados) return null
  const { dataEfetiva, dataPrevista } = dados as Lancamento
  return dataEfetiva ?? dataPrevista
}

export function lerRegistro(banco: Banco, entidade: string, id: string) {
  return banco.getFirstAsync<Guardado & { dados: string | null }>('SELECT rev, servidor, dados FROM registro WHERE entidade = ? AND id = ?', [
    entidade,
    id,
  ])
}

export function gravarLocal(banco: Banco, entidade: string, id: string, dados: unknown) {
  return banco.runAsync(
    `INSERT INTO registro (entidade, id, data, dados) VALUES (?, ?, ?, ?)
     ON CONFLICT (entidade, id) DO UPDATE SET data = excluded.data, dados = excluded.dados`,
    [entidade, id, dataDe(entidade, dados), dados ? JSON.stringify(dados) : null],
  )
}

export async function gravarServidor(banco: Banco, { entidade, id, rev, dados }: Mudanca) {
  const atual = await lerRegistro(banco, entidade, id)
  if (atual && atual.rev > rev) return
  await banco.runAsync(
    `INSERT INTO registro (entidade, id, rev, servidor) VALUES (?, ?, ?, ?)
     ON CONFLICT (entidade, id) DO UPDATE SET rev = excluded.rev, servidor = excluded.servidor`,
    [entidade, id, rev, dados ? JSON.stringify(dados) : null],
  )
}

export async function mostrarServidor(banco: Banco, entidade: string, id: string) {
  const aberta = await banco.getFirstAsync('SELECT seq FROM outbox WHERE entidade = ? AND id = ? LIMIT 1', [entidade, id])
  if (aberta) return
  const atual = await lerRegistro(banco, entidade, id)
  if (atual?.servidor) await gravarLocal(banco, entidade, id, JSON.parse(atual.servidor))
  else await apagar(banco, entidade, id)
}

async function apagar(banco: Banco, entidade: string, id: string) {
  await banco.runAsync('DELETE FROM registro WHERE entidade = ? AND id = ?', [entidade, id])
  if (entidade !== 'lancamento') return
  await banco.runAsync('DELETE FROM anexo WHERE lancamento_id = ?', [id])
  await banco.runAsync('DELETE FROM pergunta WHERE lancamento_id = ?', [id])
}
