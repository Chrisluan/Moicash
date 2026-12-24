import type { Banco } from '@/dados/banco'
import { listarCadastro } from '@/dados/lancamentos'
import type { Lancamento } from '@/dados/registros'
import type { Esquemas } from '@/lib/api'

type Conta = Esquemas['ContaResumo']
export type SaldoConta = { conta: Conta; saldoCentavos: number }
export type LinhaExtrato = { lancamento: Lancamento; valorCentavos: number; saldoCentavos: number }
export type Extrato = { conta: Conta; anteriorCentavos: number; finalCentavos: number; linhas: LinhaExtrato[] }

const movimentos = `
WITH confirmado AS (
  SELECT id, data, dados FROM registro
  WHERE entidade = 'lancamento' AND dados IS NOT NULL AND json_extract(dados, '$.dataEfetiva') IS NOT NULL
), movimento AS (
  SELECT id, data, dados, json_extract(dados, '$.contaId') AS conta, json_extract(dados, '$.valorCentavos') AS valor FROM confirmado
  UNION ALL
  SELECT c.id, c.data, c.dados, json_extract(i.value, '$.contaDestinoId'),
    COALESCE(json_extract(i.value, '$.valorDestinoCentavos'), -json_extract(i.value, '$.valorCentavos'))
  FROM confirmado c, json_each(c.dados, '$.itens') i WHERE json_extract(i.value, '$.contaDestinoId') IS NOT NULL
)`

export async function listarSaldos(banco: Banco): Promise<SaldoConta[]> {
  const contas = await listarCadastro<Conta>(banco, 'conta')
  const somas = await banco.getAllAsync<{ conta: string; total: number }>(
    `${movimentos} SELECT conta, SUM(valor) AS total FROM movimento GROUP BY conta`,
    [],
  )
  const porConta = new Map(somas.map(({ conta, total }) => [conta, total]))
  return contas
    .filter(({ arquivada }) => !arquivada)
    .map((conta) => ({ conta, saldoCentavos: conta.saldoInicialCentavos + (porConta.get(conta.id) ?? 0) }))
}

export async function lerExtrato(banco: Banco, contaId: string, de: string, ate: string): Promise<Extrato | null> {
  const conta = (await listarCadastro<Conta>(banco, 'conta')).find(({ id }) => id === contaId)
  if (!conta) return null
  const antes = await banco.getFirstAsync<{ total: number | null }>(
    `${movimentos} SELECT SUM(valor) AS total FROM movimento WHERE conta = ? AND data < ?`,
    [contaId, de],
  )
  const doPeriodo = await banco.getAllAsync<{ dados: string; total: number }>(
    `${movimentos} SELECT dados, SUM(valor) AS total FROM movimento WHERE conta = ? AND data BETWEEN ? AND ? GROUP BY id ORDER BY data, id`,
    [contaId, de, ate],
  )
  const anteriorCentavos = conta.saldoInicialCentavos + (antes?.total ?? 0)
  let saldoCentavos = anteriorCentavos
  const linhas = doPeriodo.map(({ dados, total }) => {
    saldoCentavos += total
    return { lancamento: JSON.parse(dados) as Lancamento, valorCentavos: total, saldoCentavos }
  })
  return { conta, anteriorCentavos, finalCentavos: saldoCentavos, linhas: linhas.reverse() }
}
