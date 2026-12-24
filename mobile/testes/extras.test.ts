import { randomUUID } from 'node:crypto'
import { beforeAll, describe, expect, test } from 'vitest'
import { anexar, listarAnexos } from '@/dados/anexos'
import type { Banco } from '@/dados/banco'
import { buscarLancamento, confirmarLancamento, excluirLancamento, lerEstado, salvarLancamento } from '@/dados/lancamentos'
import { proximaPergunta, responder } from '@/dados/perguntas'
import { lerExtrato, listarSaldos } from '@/dados/saldos'
import { sincronizar } from '@/dados/sincronizar'
import { chamar, criarCliente, type Esquemas, type Pedir } from '@/lib/api'
import { despesa, novoBanco } from './apoio'

const servidor = process.env.MOICASH_API ?? ''
const png = { nome: 'nota "1".png', tipo: 'image/png', conteudo: new Uint8Array([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 1, 2, 13, 10, 45, 45]) }

const receita = (contaId: string, valorCentavos: number, dataEfetiva: string | null = null) => ({
  ...despesa(contaId, 0, 'Salário'),
  dataEfetiva,
  itens: [{ tipo: 'receita' as const, valorCentavos }],
})

describe.skipIf(!servidor)('saldos, anexos e perguntas com a API', () => {
  let pedir: Pedir
  let tenantId: string
  let banco1: string
  let banco2: string

  beforeAll(async () => {
    const [email, senha] = [`${randomUUID()}@teste.local`, randomUUID()]
    await chamar(`${servidor}/api/auth/cadastrar`, 'POST', { nome: 'App', email, senha, nomeEspaco: 'Casa', tipoEspaco: 'pessoal' })
    const tokens = await chamar<Esquemas['TokensMobile']>(`${servidor}/api/auth/mobile/entrar`, 'POST', { email, senha })
    pedir = criarCliente({ servidor, refresh: tokens.refreshToken, aoRenovar: async () => undefined }, tokens.accessToken)
    tenantId = (await pedir<Esquemas['Perfil']>('GET', '/api/eu')).espacoAtual!.id
    const conta = async (nome: string, saldoInicialCentavos: number) =>
      (await pedir<Esquemas['ContaResumo']>('POST', '/api/contas', { nome, tipo: 'corrente', saldoInicialCentavos, saldoInicialData: '2026-01-01' })).id
    banco1 = await conta('Banco', 10_000)
    banco2 = await conta('Inter', 0)
    await pedir('POST', '/api/transferencias', { nome: 'Guardar', contaOrigemId: banco1, contaDestinoId: banco2, tipo: 'percentual', percentualCentesimos: 1_000 })
  })

  const sync = (banco: Banco, com = pedir) => sincronizar(banco, com, tenantId, () => undefined)

  test('anexo guardado sem internet sobe depois do lançamento e não duplica', async () => {
    const banco = await novoBanco()
    await sync(banco)
    const id = await salvarLancamento(banco, despesa(banco1, 100, 'Com nota'), undefined, [png])
    expect(await lerEstado(banco)).toMatchObject({ pendentes: 2 })
    const perde: Pedir = async (metodo, caminho, corpo, formato) => {
      const resposta = await pedir(metodo, caminho, corpo, formato)
      if (caminho.endsWith('/anexos')) throw new TypeError('sem rede')
      return resposta as never
    }
    await expect(sync(banco, perde)).rejects.toThrow('sem rede')
    expect(await listarAnexos(banco, id)).toHaveLength(1)
    await sync(banco)
    expect(await listarAnexos(banco, id)).toEqual([])
    const { anexos } = (await buscarLancamento(banco, id))!.lancamento
    expect(anexos).toMatchObject([{ tipoConteudo: 'image/png', tamanhoBytes: png.conteudo.length }])
    expect([...(await pedir<Uint8Array>('GET', `/api/anexos/${anexos[0].id}`, undefined, 'bytes'))]).toEqual([...png.conteudo])
    expect(await lerEstado(banco)).toMatchObject({ pendentes: 0, atencao: 0 })
  })

  test('anexo recusado fica visível com o motivo e some com o lançamento', async () => {
    const banco = await novoBanco()
    const id = await salvarLancamento(banco, despesa(banco1, 100, 'Texto'))
    await sync(banco)
    await anexar(banco, id, { nome: 'a.pdf', tipo: 'application/pdf', conteudo: new Uint8Array([1, 2, 3]) })
    await sync(banco)
    expect(await listarAnexos(banco, id)).toMatchObject([{ estado: 'erro', mensagem: expect.stringContaining('PDF') }])
    expect(await lerEstado(banco)).toMatchObject({ pendentes: 0, atencao: 1 })
    await excluirLancamento(banco, id)
    await sync(banco)
    expect(await lerEstado(banco)).toMatchObject({ pendentes: 0, atencao: 0 })
  })

  test('entrada pergunta a transferência programada e a resposta vale depois de sincronizar', async () => {
    const banco = await novoBanco()
    const id = await salvarLancamento(banco, receita(banco1, 50_000, '2026-12-05'))
    expect(await proximaPergunta(banco)).toBeNull()
    await sync(banco)
    const pergunta = (await proximaPergunta(banco))!
    expect(pergunta).toMatchObject({ lancamento: { id }, sugestoes: [{ nome: 'Guardar', valorCentavos: 5_000 }] })
    await responder(banco, id, [pergunta.sugestoes[0].regraId])
    expect(await proximaPergunta(banco)).toBeNull()
    const antes = await listarSaldos(banco)
    await sync(banco)
    const depois = await listarSaldos(banco)
    const de = (lista: typeof antes, conta: string) => lista.find((saldo) => saldo.conta.id === conta)!.saldoCentavos
    expect([de(depois, banco1) - de(antes, banco1), de(depois, banco2) - de(antes, banco2)]).toEqual([-5_000, 5_000])
  })

  test('recusar a pergunta não transfere e confirmar a entrada pergunta de novo', async () => {
    const banco = await novoBanco()
    const id = await salvarLancamento(banco, receita(banco1, 20_000))
    await sync(banco)
    await responder(banco, id, [])
    await sync(banco)
    expect(await proximaPergunta(banco)).toBeNull()
    await confirmarLancamento(banco, (await buscarLancamento(banco, id))!.lancamento, '2026-12-10')
    await sync(banco)
    expect(await proximaPergunta(banco)).toMatchObject({ lancamento: { id }, sugestoes: [{ valorCentavos: 2_000 }] })
  })

  test('saldos e extrato locais batem com o servidor', async () => {
    const banco = await novoBanco()
    await sync(banco)
    await salvarLancamento(banco, { ...despesa(banco1, 1_234, 'Novembro'), dataPrevista: '2026-11-10', dataEfetiva: '2026-11-10' })
    await salvarLancamento(banco, despesa(banco1, 777, 'Dezembro', { dataEfetiva: '2026-12-15' }))
    await salvarLancamento(banco, despesa(banco1, 999, 'Só previsto'))
    await sync(banco)
    const servidorSaldos = await pedir<Esquemas['Saldos']>('GET', '/api/contas/saldos')
    const locais = await listarSaldos(banco)
    expect(locais.map(({ conta, saldoCentavos }) => [conta.id, saldoCentavos]).sort()).toEqual(
      servidorSaldos.contas.map(({ contaId, confirmadoCentavos }) => [contaId, confirmadoCentavos]).sort(),
    )
    const extrato = (await lerExtrato(banco, banco1, '2026-12-01', '2026-12-31'))!
    expect(extrato.linhas.map(({ lancamento }) => lancamento.descricao)).not.toContain('Só previsto')
    expect(extrato.linhas.map(({ lancamento }) => lancamento.descricao)).not.toContain('Novembro')
    expect(extrato.anteriorCentavos).toBe(10_000 - 1_234)
    expect(extrato.finalCentavos).toBe(locais.find(({ conta }) => conta.id === banco1)!.saldoCentavos)
    expect(extrato.linhas[0].saldoCentavos).toBe(extrato.finalCentavos)
  })
})
