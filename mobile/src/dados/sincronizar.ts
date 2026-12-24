import { enviarAnexos } from '@/dados/anexos'
import { type Banco, transacao } from '@/dados/banco'
import { concluir, type Resultado, separarLote } from '@/dados/fila'
import { atualizarPerguntas, enviarRespostas } from '@/dados/perguntas'
import { gravarServidor, type Mudanca, mostrarServidor } from '@/dados/registros'
import type { Esquemas, Pedir } from '@/lib/api'

type Pagina = Omit<Esquemas['RespostaMudancas'], 'mudancas'> & { mudancas: Mudanca[] }
type Cursor = { rev: number; permissao: number | null }

const PAGINA = 500

export async function sincronizar(banco: Banco, pedir: Pedir, tenantId: string, aoMudar: () => void) {
  await selecionarEspaco(pedir, tenantId)
  await enviar(banco, pedir, aoMudar)
  await enviarAnexos(banco, pedir, aoMudar)
  await enviarRespostas(banco, pedir)
  await atualizarPerguntas(banco, pedir)
  await receber(banco, pedir, aoMudar)
  await banco.runAsync('UPDATE cursor SET sincronizado_em = ?', [new Date().toISOString()])
  aoMudar()
}

export async function selecionarEspaco(pedir: Pedir, tenantId: string) {
  const { espacoAtual } = await pedir<Esquemas['Perfil']>('GET', '/api/eu')
  if (espacoAtual?.id !== tenantId) await pedir('POST', `/api/espacos/${tenantId}/selecionar`)
}

async function enviar(banco: Banco, pedir: Pedir, aoMudar: () => void) {
  for (let lote = await separarLote(banco); lote.length > 0; lote = await separarLote(banco)) {
    const { resultados } = await pedir<{ resultados: Resultado[] }>('POST', '/api/sync', {
      operacoes: lote.map(({ op_id, entidade, id, acao, rev_base, dados }) => ({
        opId: op_id,
        entidade,
        id,
        acao,
        revBase: rev_base,
        dados: dados ? JSON.parse(dados) : null,
      })),
    })
    const porOperacao = new Map(resultados.map((resultado) => [resultado.opId, resultado]))
    for (const operacao of lote) {
      const resultado = porOperacao.get(operacao.op_id)
      if (!resultado) throw new Error('O servidor não respondeu por todas as operações')
      await concluir(banco, operacao, resultado)
    }
    aoMudar()
  }
}

async function receber(banco: Banco, pedir: Pedir, aoMudar: () => void) {
  for (let continuar = true; continuar; ) {
    const { rev, permissao } = (await banco.getFirstAsync<Cursor>('SELECT rev, permissao FROM cursor', []))!
    const consulta = `Desde=${rev}&Limite=${PAGINA}${permissao === null ? '' : `&Permissao=${permissao}`}`
    const pagina = await pedir<Pagina>('GET', `/api/sync?${consulta}`)
    await transacao(banco, () => guardar(banco, pagina))
    aoMudar()
    continuar = pagina.temMais
  }
}

async function guardar(banco: Banco, { mudancas, rev, permissao, ressincronizar }: Pagina) {
  if (ressincronizar) {
    await banco.runAsync(
      'DELETE FROM registro WHERE NOT EXISTS (SELECT 1 FROM outbox o WHERE o.entidade = registro.entidade AND o.id = registro.id)',
      [],
    )
  }
  for (const mudanca of mudancas) {
    await gravarServidor(banco, mudanca)
    await mostrarServidor(banco, mudanca.entidade, mudanca.id)
  }
  await banco.runAsync('UPDATE cursor SET rev = ?, permissao = ?', [rev, permissao])
}
