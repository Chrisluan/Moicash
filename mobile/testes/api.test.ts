import { randomUUID } from 'node:crypto'
import { beforeAll, describe, expect, test } from 'vitest'
import { descartar, manterMinha } from '@/dados/fila'
import {
  comoDados,
  confirmarLancamento,
  excluirLancamento,
  lerEstado,
  listarCadastro,
  listarPendencias,
  listarPeriodo,
  salvarLancamento,
} from '@/dados/lancamentos'
import { sincronizar } from '@/dados/sincronizar'
import { chamar, criarCliente, ErroApi, type Esquemas, type Pedir } from '@/lib/api'
import { despesa, novoBanco } from './apoio'

const servidor = process.env.FINANCAS_API ?? ''
const nada = () => undefined

describe.skipIf(!servidor)('sincronização com a API', () => {
  const email = `${randomUUID()}@teste.local`
  const senha = randomUUID()
  let tokens: Esquemas['TokensMobile']
  let pedir: Pedir
  let tenantId: string
  let contaId: string
  let refresh: string

  beforeAll(async () => {
    await chamar(`${servidor}/api/auth/cadastrar`, 'POST', { nome: 'App', email, senha, nomeEspaco: 'Casa', tipoEspaco: 'pessoal' })
    tokens = await chamar(`${servidor}/api/auth/mobile/entrar`, 'POST', { email, senha })
    refresh = tokens.refreshToken
    pedir = criarCliente({
      servidor,
      refresh,
      aoRenovar: async (novo) => {
        refresh = novo
      },
    })
    tenantId = (await pedir<Esquemas['Perfil']>('GET', '/api/eu')).espacoAtual!.id
    contaId = (
      await pedir<Esquemas['ContaResumo']>('POST', '/api/contas', {
        nome: 'Banco',
        tipo: 'corrente',
        saldoInicialCentavos: 0,
        saldoInicialData: '2026-01-01',
      })
    ).id
  })

  const sync = (banco: Awaited<ReturnType<typeof novoBanco>>, com = pedir) => sincronizar(banco, com, tenantId, nada)
  const dezembro = (banco: Awaited<ReturnType<typeof novoBanco>>) => listarPeriodo(banco, '2026-12-01', '2026-12-31')
  const achar = async (banco: Awaited<ReturnType<typeof novoBanco>>, descricao: string) =>
    (await dezembro(banco)).find((linha) => linha.lancamento.descricao === descricao)

  test('renova o acesso uma vez mesmo com pedidos simultâneos', async () => {
    const antes = refresh
    const cliente = criarCliente(
      {
        servidor,
        refresh,
        aoRenovar: async (novo) => {
          refresh = novo
        },
      },
      'vencido',
    )
    await Promise.all([cliente('GET', '/api/eu'), cliente('GET', '/api/contas'), cliente('GET', '/api/tags')])
    expect(refresh).not.toBe(antes)
    pedir = cliente
  })

  test('cria offline, envia e aparece em outro aparelho', async () => {
    const [a, b] = [await novoBanco(), await novoBanco()]
    await salvarLancamento(a, despesa(contaId, 1_500, 'Feira'))
    expect(await achar(a, 'Feira')).toMatchObject({ situacao: 'pendente', lancamento: { valorCentavos: -1_500 } })
    await sync(a)
    await sync(b)
    expect(await achar(a, 'Feira')).toMatchObject({ situacao: 'sincronizado' })
    expect((await achar(b, 'Feira'))!.lancamento).toEqual((await achar(a, 'Feira'))!.lancamento)
    expect((await listarCadastro(b, 'conta')).map((conta) => conta.nome)).toEqual(['Banco'])
    expect(await lerEstado(b)).toMatchObject({ pendentes: 0, atencao: 0, sincronizadoEm: expect.any(String) })
  })

  test('resposta perdida não duplica e a edição seguinte também chega', async () => {
    const banco = await novoBanco()
    await sync(banco)
    const id = await salvarLancamento(banco, despesa(contaId, 100, 'Queda'))
    const cai: Pedir = async (metodo, caminho, corpo) => {
      const resposta = await pedir(metodo, caminho, corpo)
      if (metodo === 'POST') throw new TypeError('sem rede')
      return resposta as never
    }
    await expect(sync(banco, cai)).rejects.toThrow('sem rede')
    const { lancamento } = (await achar(banco, 'Queda'))!
    await salvarLancamento(banco, despesa(contaId, 250, 'Queda'), lancamento)
    await sync(banco)
    const iguais = (await dezembro(banco)).filter((linha) => linha.lancamento.descricao === 'Queda')
    expect(iguais).toMatchObject([{ situacao: 'sincronizado', lancamento: { id, valorCentavos: -250 } }])
  })

  test('criar e excluir antes de enviar não chega ao servidor', async () => {
    const banco = await novoBanco()
    const id = await salvarLancamento(banco, despesa(contaId, 100, 'Some'))
    await excluirLancamento(banco, id)
    expect(await lerEstado(banco)).toMatchObject({ pendentes: 0 })
    await sync(banco)
    await expect(pedir('GET', `/api/lancamentos/${id}`)).rejects.toMatchObject({ status: 404 })
  })

  test('confirma, preserva o restante e exclui nos dois aparelhos', async () => {
    const [a, b] = [await novoBanco(), await novoBanco()]
    await salvarLancamento(a, despesa(contaId, 700, 'Luz', { observacao: 'Nota', formaPagamento: 'pix' }))
    await sync(a)
    const antes = (await achar(a, 'Luz'))!.lancamento
    await confirmarLancamento(a, antes, '2026-12-11')
    await sync(a)
    const depois = (await achar(a, 'Luz'))!.lancamento
    expect(depois).toMatchObject({ status: 'confirmado', dataEfetiva: '2026-12-11', observacao: 'Nota', formaPagamento: 'pix' })
    await sync(b)
    await excluirLancamento(b, depois.id)
    expect(await achar(b, 'Luz')).toBeUndefined()
    await sync(b)
    await sync(a)
    expect(await achar(a, 'Luz')).toBeUndefined()
    expect(await lerEstado(a)).toMatchObject({ pendentes: 0, atencao: 0 })
  })

  test('conflito guarda as duas versões e respeita a escolha', async () => {
    const [a, b] = [await novoBanco(), await novoBanco()]
    await salvarLancamento(a, despesa(contaId, 10, 'Base'))
    await sync(a)
    await sync(b)
    const base = (await achar(a, 'Base'))!.lancamento
    const editar = (banco: typeof a, valor: number, de = base) =>
      salvarLancamento(banco, { ...comoDados(de), itens: [{ tipo: 'despesa', valorCentavos: -valor }] }, de)

    await editar(a, 20)
    await editar(b, 30)
    await sync(a)
    await sync(b)
    expect(await achar(b, 'Base')).toMatchObject({ situacao: 'conflito', lancamento: { valorCentavos: -30 }, servidor: { valorCentavos: -20 } })
    await expect(editar(b, 40)).rejects.toThrow('Escolha antes')
    await descartar(b, 'lancamento', base.id)
    expect(await achar(b, 'Base')).toMatchObject({ situacao: 'sincronizado', lancamento: { valorCentavos: -20 } })

    await editar(a, 50, (await achar(a, 'Base'))!.lancamento)
    await editar(b, 60, (await achar(b, 'Base'))!.lancamento)
    await sync(a)
    await sync(b)
    await manterMinha(b, 'lancamento', base.id)
    await sync(b)
    await sync(a)
    expect(await achar(a, 'Base')).toMatchObject({ situacao: 'sincronizado', lancamento: { valorCentavos: -60 } })
  })

  test('manter a minha depois de excluído no servidor recria o lançamento', async () => {
    const [a, b] = [await novoBanco(), await novoBanco()]
    const id = await salvarLancamento(a, despesa(contaId, 10, 'Volta'))
    await sync(a)
    await sync(b)
    await excluirLancamento(a, id)
    await sync(a)
    await confirmarLancamento(b, (await achar(b, 'Volta'))!.lancamento, '2026-12-12')
    await sync(b)
    expect(await achar(b, 'Volta')).toMatchObject({ situacao: 'conflito', servidor: null })
    await manterMinha(b, 'lancamento', id)
    await sync(b)
    await sync(a)
    const recriado = (await achar(a, 'Volta'))!
    expect(recriado).toMatchObject({ situacao: 'sincronizado', lancamento: { status: 'confirmado' } })
    expect(recriado.lancamento.id).not.toBe(id)
  })

  test('recusado continua visível com o motivo até corrigir', async () => {
    const banco = await novoBanco()
    await salvarLancamento(banco, despesa(randomUUID(), 10, 'Recusado'))
    await salvarLancamento(banco, despesa(contaId, 10, 'Aceito'))
    await sync(banco)
    expect(await achar(banco, 'Aceito')).toMatchObject({ situacao: 'sincronizado' })
    const [recusado] = await listarPendencias(banco)
    expect(recusado).toMatchObject({ situacao: 'erro', mensagem: expect.any(String), lancamento: { descricao: 'Recusado' } })
    await salvarLancamento(banco, despesa(contaId, 10, 'Recusado'), recusado.lancamento)
    await sync(banco)
    expect(await achar(banco, 'Recusado')).toMatchObject({ situacao: 'sincronizado' })
    expect(await lerEstado(banco)).toMatchObject({ pendentes: 0, atencao: 0 })
  })

  test('repetição criada offline traz as próximas depois de sincronizar', async () => {
    const banco = await novoBanco()
    await salvarLancamento(
      banco,
      despesa(contaId, 300, 'Curso', { recorrencia: { tipo: 'parcelada', frequencia: 'mensal', parcelas: 3, fimDeSemana: 'manter' } }),
    )
    await sync(banco)
    const todos = (await listarPeriodo(banco, '2026-12-01', '2027-12-31')).filter((linha) => linha.lancamento.descricao === 'Curso')
    expect(todos.map((linha) => linha.lancamento.valorCentavos)).toEqual([-100, -100, -100])
  })

  test('sincroniza sempre no espaço do banco local', async () => {
    const banco = await novoBanco()
    await sync(banco)
    await pedir('POST', '/api/espacos', { nome: 'Outro', tipo: 'pessoal' })
    const outro = (await pedir<Esquemas['Perfil']>('GET', '/api/eu')).espacos.find((espaco) => espaco.id !== tenantId)!
    await pedir('POST', `/api/espacos/${outro.id}/selecionar`)
    await salvarLancamento(banco, despesa(contaId, 10, 'Certo'))
    await sync(banco)
    expect(await achar(banco, 'Certo')).toMatchObject({ situacao: 'sincronizado' })
  })

  test('sessão encerrada pede nova entrada e guarda o que não foi enviado', async () => {
    const banco = await novoBanco()
    await salvarLancamento(banco, despesa(contaId, 10, 'Guardado'))
    await pedir('POST', '/api/auth/sair')
    await expect(sync(banco)).rejects.toSatisfy((erro) => erro instanceof ErroApi && erro.status === 401)
    expect(await achar(banco, 'Guardado')).toMatchObject({ situacao: 'pendente' })
    tokens = await chamar(`${servidor}/api/auth/mobile/entrar`, 'POST', { email, senha })
    pedir = criarCliente({ servidor, refresh: tokens.refreshToken, aoRenovar: async () => undefined }, tokens.accessToken)
    await sync(banco)
    expect(await achar(banco, 'Guardado')).toMatchObject({ situacao: 'sincronizado' })
  })
})
