import { type Banco, transacao } from '@/dados/banco'
import { gravarLocal, gravarServidor, lerRegistro, mostrarServidor } from '@/dados/registros'
import type { Esquemas } from '@/lib/api'
import { novoId } from '@/lib/ids'

export type Acao = 'criar' | 'editar' | 'excluir'
export type EstadoOperacao = 'pendente' | 'conflito' | 'erro'

export type Operacao = {
  seq: number
  op_id: string
  entidade: string
  id: string
  acao: Acao
  rev_base: number | null
  dados: string | null
  estado: EstadoOperacao
  enviada: number
  codigo: string | null
  mensagem: string | null
}

export type Resultado = Omit<Esquemas['ResultadoSync'], 'atual'> & { atual?: unknown }

type Alteracao = { entidade: string; id: string; acao: Acao; dados: unknown; local: unknown }

const LOTE = 50

export function alterar(banco: Banco, alteracao: Alteracao, junto?: () => Promise<void>) {
  return transacao(banco, async () => {
    await enfileirar(banco, alteracao)
    await junto?.()
  })
}

export function descartar(banco: Banco, entidade: string, id: string) {
  return transacao(banco, async () => {
    if (await emEnvio(banco, entidade, id)) throw new Error('Aguarde o envio terminar')
    await banco.runAsync('DELETE FROM outbox WHERE entidade = ? AND id = ?', [entidade, id])
    await mostrarServidor(banco, entidade, id)
  })
}

export function manterMinha(banco: Banco, entidade: string, id: string) {
  return transacao(banco, async () => {
    const operacao = await ultima(banco, entidade, id)
    const registro = await lerRegistro(banco, entidade, id)
    if (!operacao || !registro) return
    await banco.runAsync('DELETE FROM outbox WHERE entidade = ? AND id = ?', [entidade, id])
    if (registro.servidor) {
      await inserir(banco, { ...operacao, acao: operacao.acao === 'excluir' ? 'excluir' : 'editar', rev_base: registro.rev })
      return
    }
    await banco.runAsync('DELETE FROM registro WHERE entidade = ? AND id = ?', [entidade, id])
    if (operacao.acao === 'excluir' || !registro.dados) return
    const novo = novoId()
    await banco.runAsync('UPDATE anexo SET lancamento_id = ? WHERE lancamento_id = ?', [novo, id])
    await banco.runAsync('UPDATE pergunta SET lancamento_id = ? WHERE lancamento_id = ?', [novo, id])
    await gravarLocal(banco, entidade, novo, { ...JSON.parse(registro.dados), id: novo })
    await inserir(banco, { ...operacao, id: novo, acao: 'criar', rev_base: null })
  })
}

export function separarLote(banco: Banco) {
  return transacao(banco, async () => {
    const lote = await banco.getAllAsync<Operacao>(
      `SELECT * FROM outbox o WHERE estado = 'pendente'
       AND NOT EXISTS (SELECT 1 FROM outbox a WHERE a.entidade = o.entidade AND a.id = o.id AND a.seq < o.seq)
       ORDER BY seq LIMIT ?`,
      [LOTE],
    )
    for (const { seq } of lote) await banco.runAsync('UPDATE outbox SET enviada = 1 WHERE seq = ?', [seq])
    return lote
  })
}

export function concluir(banco: Banco, operacao: Operacao, resultado: Resultado) {
  return transacao(banco, async () => {
    const { entidade, id, seq } = operacao
    if (!(await banco.getFirstAsync('SELECT seq FROM outbox WHERE seq = ?', [seq]))) return
    const atual = resultado.atual as { rev: number } | null | undefined
    if (atual) await gravarServidor(banco, { entidade, id, rev: atual.rev, dados: atual })
    if (resultado.estado === 'aplicada') {
      await aplicada(banco, operacao, atual?.rev)
      return
    }
    if (resultado.estado === 'conflito' && !atual) {
      await banco.runAsync('UPDATE registro SET servidor = NULL WHERE entidade = ? AND id = ?', [entidade, id])
    }
    await recusada(banco, operacao, resultado)
  })
}

async function aplicada(banco: Banco, { entidade, id, seq }: Operacao, rev: number | undefined) {
  await banco.runAsync('DELETE FROM outbox WHERE seq = ?', [seq])
  if (rev === undefined) {
    await banco.runAsync('UPDATE registro SET servidor = NULL WHERE entidade = ? AND id = ?', [entidade, id])
  } else {
    await banco.runAsync('UPDATE outbox SET rev_base = ? WHERE entidade = ? AND id = ?', [rev, entidade, id])
  }
  await mostrarServidor(banco, entidade, id)
}

async function recusada(banco: Banco, operacao: Operacao, { estado, codigo, mensagem }: Resultado) {
  const { entidade, id, seq } = operacao
  const situacao = estado === 'conflito' ? 'conflito' : 'erro'
  const seguinte = await banco.getFirstAsync<Operacao>('SELECT * FROM outbox WHERE entidade = ? AND id = ? AND seq > ?', [entidade, id, seq])
  if (!seguinte) {
    await marcar(banco, seq, situacao, codigo, mensagem)
    return
  }

  await banco.runAsync('DELETE FROM outbox WHERE seq = ?', [seq])
  if (operacao.acao === 'criar' && seguinte.acao === 'excluir') {
    await banco.runAsync('DELETE FROM outbox WHERE seq = ?', [seguinte.seq])
    await mostrarServidor(banco, entidade, id)
    return
  }

  const acao = operacao.acao === 'criar' ? 'criar' : seguinte.acao
  await banco.runAsync('UPDATE outbox SET acao = ?, rev_base = ? WHERE seq = ?', [acao, operacao.rev_base, seguinte.seq])
  if (situacao === 'conflito') await marcar(banco, seguinte.seq, situacao, codigo, mensagem)
}

function marcar(banco: Banco, seq: number, estado: EstadoOperacao, codigo?: string | null, mensagem?: string | null) {
  return banco.runAsync('UPDATE outbox SET estado = ?, codigo = ?, mensagem = ? WHERE seq = ?', [estado, codigo ?? null, mensagem ?? null, seq])
}

async function enfileirar(banco: Banco, { entidade, id, acao, dados, local }: Alteracao) {
  const anterior = await ultima(banco, entidade, id)
  if (anterior?.estado === 'conflito') throw new Error('Escolha antes qual versão manter')
  const registro = await lerRegistro(banco, entidade, id)
  await gravarLocal(banco, entidade, id, local)
  const nova = { entidade, id, acao, dados: dados ? JSON.stringify(dados) : null }
  if (!anterior || (anterior.estado === 'pendente' && anterior.enviada)) {
    await inserir(banco, { ...nova, rev_base: acao === 'criar' ? null : (registro?.rev ?? 0) })
    return
  }

  await banco.runAsync('DELETE FROM outbox WHERE seq = ?', [anterior.seq])
  if (anterior.acao === 'criar' && acao === 'excluir') {
    await mostrarServidor(banco, entidade, id)
    return
  }
  await inserir(banco, { ...nova, acao: anterior.acao === 'criar' ? 'criar' : acao, rev_base: anterior.rev_base })
}

function inserir(banco: Banco, { entidade, id, acao, rev_base, dados }: Pick<Operacao, 'entidade' | 'id' | 'acao' | 'rev_base' | 'dados'>) {
  return banco.runAsync('INSERT INTO outbox (op_id, entidade, id, acao, rev_base, dados) VALUES (?, ?, ?, ?, ?, ?)', [
    novoId(),
    entidade,
    id,
    acao,
    rev_base,
    dados,
  ])
}

function ultima(banco: Banco, entidade: string, id: string) {
  return banco.getFirstAsync<Operacao>('SELECT * FROM outbox WHERE entidade = ? AND id = ? ORDER BY seq DESC LIMIT 1', [entidade, id])
}

function emEnvio(banco: Banco, entidade: string, id: string) {
  return banco.getFirstAsync("SELECT seq FROM outbox WHERE entidade = ? AND id = ? AND estado = 'pendente' AND enviada = 1", [entidade, id])
}
