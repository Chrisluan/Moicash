import type { Banco } from '@/dados/banco'
import { alterar, type EstadoOperacao } from '@/dados/fila'
import type { Lancamento } from '@/dados/registros'
import type { Esquemas } from '@/lib/api'
import { novoId } from '@/lib/ids'
import { type Arquivo, guardarAnexos } from '@/dados/anexos'
import { perguntar } from '@/dados/perguntas'

export type { Lancamento } from '@/dados/registros'
export type DadosLancamento = Esquemas['DadosLancamento']
export type Situacao = EstadoOperacao | 'sincronizado'
export type Linha = {
  lancamento: Lancamento
  situacao: Situacao
  mensagem: string | null
  servidor: Lancamento | null
  excluido: boolean
}

type LinhaBanco = { dados: string | null; servidor: string | null; estado: EstadoOperacao | null; mensagem: string | null }

const selecao = `
SELECT r.dados, r.servidor, o.estado, o.mensagem FROM registro r
LEFT JOIN outbox o ON o.seq = (SELECT MAX(seq) FROM outbox WHERE entidade = r.entidade AND id = r.id)
WHERE r.entidade = 'lancamento'`

export async function listarPeriodo(banco: Banco, de: string, ate: string) {
  const linhas = await banco.getAllAsync<LinhaBanco>(`${selecao} AND r.data BETWEEN ? AND ? AND r.dados IS NOT NULL ORDER BY r.data DESC, r.id DESC`, [
    de,
    ate,
  ])
  return linhas.map(comoLinha)
}

export async function listarPendencias(banco: Banco) {
  const linhas = await banco.getAllAsync<LinhaBanco>(
    `${selecao} AND o.seq IS NOT NULL ORDER BY o.estado = 'pendente', o.seq`,
    [],
  )
  return linhas.map(comoLinha)
}

export async function buscarLancamento(banco: Banco, id: string) {
  const linha = await banco.getFirstAsync<LinhaBanco>(`${selecao} AND r.id = ?`, [id])
  return linha ? comoLinha(linha) : null
}

export async function listarCadastro<T extends { nome: string; arquivada: boolean }>(banco: Banco, entidade: string) {
  const linhas = await banco.getAllAsync<{ dados: string }>('SELECT dados FROM registro WHERE entidade = ? AND dados IS NOT NULL', [entidade])
  return linhas.map(({ dados }) => JSON.parse(dados) as T).sort((a, b) => a.nome.localeCompare(b.nome, 'pt-BR'))
}

export async function lerEstado(banco: Banco) {
  const contagem = await banco.getFirstAsync<{ pendentes: number; atencao: number }>(
    "SELECT COUNT(CASE WHEN estado = 'pendente' THEN 1 END) AS pendentes, COUNT(CASE WHEN estado <> 'pendente' THEN 1 END) AS atencao FROM outbox",
    [],
  )
  const anexos = await banco.getFirstAsync<{ pendentes: number; atencao: number }>(
    "SELECT COUNT(CASE WHEN estado = 'pendente' THEN 1 END) AS pendentes, COUNT(CASE WHEN estado = 'erro' THEN 1 END) AS atencao FROM anexo",
    [],
  )
  const cursor = await banco.getFirstAsync<{ sincronizado_em: string | null }>('SELECT sincronizado_em FROM cursor', [])
  return {
    pendentes: contagem!.pendentes + anexos!.pendentes,
    atencao: contagem!.atencao + anexos!.atencao,
    sincronizadoEm: cursor!.sincronizado_em,
  }
}

export async function salvarLancamento(banco: Banco, dados: DadosLancamento, anterior?: Lancamento, arquivos: Arquivo[] = []) {
  const id = anterior?.id ?? novoId()
  const entrou = !anterior || (!anterior.dataEfetiva && dados.dataEfetiva)
  await alterar(
    banco,
    { entidade: 'lancamento', id, acao: anterior ? 'editar' : 'criar', dados, local: comoResumo(id, dados, anterior) },
    async () => {
      await guardarAnexos(banco, id, arquivos)
      if (entrou && dados.itens.some((item) => item.tipo === 'receita')) await perguntar(banco, id)
    },
  )
  return id
}

export function excluirLancamento(banco: Banco, id: string) {
  return alterar(banco, { entidade: 'lancamento', id, acao: 'excluir', dados: null, local: null })
}

export function confirmarLancamento(banco: Banco, lancamento: Lancamento, dataEfetiva: string | null) {
  return salvarLancamento(banco, { ...comoDados(lancamento), dataEfetiva }, lancamento)
}

export function comoDados(lancamento: Lancamento): DadosLancamento {
  return {
    contaId: lancamento.contaId,
    descricao: lancamento.descricao,
    dataPrevista: lancamento.dataPrevista,
    dataEfetiva: lancamento.dataEfetiva,
    dataCompetencia: lancamento.dataCompetencia === lancamento.dataPrevista ? null : lancamento.dataCompetencia,
    contatoId: lancamento.contatoId,
    formaPagamento: lancamento.formaPagamento,
    observacao: lancamento.observacao,
    tagIds: lancamento.tagIds,
    escopo: 'este',
    fatura: lancamento.fatura?.escolhida ? lancamento.fatura.competencia : null,
    recorrencia: null,
    itens: lancamento.itens.map((item) => ({
      tipo: item.tipo,
      valorCentavos: item.valorCentavos,
      categoriaId: item.categoriaId,
      centroId: item.centroId,
      projetoId: item.projetoId,
      contaDestinoId: item.contaDestinoId,
      valorDestinoCentavos: item.valorDestinoCentavos,
    })),
  }
}

function comoResumo(id: string, dados: DadosLancamento, anterior?: Lancamento): Lancamento {
  return {
    ordem: 0,
    estornado: false,
    estornoDeId: null,
    serie: null,
    fatura: null,
    anexos: [],
    ...anterior,
    id,
    rev: anterior?.rev ?? 0,
    contaId: dados.contaId,
    descricao: dados.descricao,
    dataPrevista: dados.dataPrevista,
    dataEfetiva: dados.dataEfetiva ?? null,
    dataCompetencia: dados.dataCompetencia ?? dados.dataPrevista,
    contatoId: dados.contatoId ?? null,
    formaPagamento: dados.formaPagamento ?? null,
    observacao: dados.observacao ?? null,
    tagIds: dados.tagIds ?? [],
    status: dados.dataEfetiva ? 'confirmado' : 'agendado',
    valorCentavos: dados.itens.reduce((soma, item) => soma + item.valorCentavos, 0),
    itens: dados.itens.map((item) => ({
      tipo: item.tipo,
      valorCentavos: item.valorCentavos,
      categoriaId: item.categoriaId ?? null,
      centroId: item.centroId ?? null,
      projetoId: item.projetoId ?? null,
      contaDestinoId: item.contaDestinoId ?? null,
      valorDestinoCentavos: item.valorDestinoCentavos ?? null,
      conciliadoDestino: false,
    })),
  }
}

function comoLinha({ dados, servidor, estado, mensagem }: LinhaBanco): Linha {
  const doServidor = servidor ? (JSON.parse(servidor) as Lancamento) : null
  return {
    lancamento: dados ? (JSON.parse(dados) as Lancamento) : doServidor!,
    situacao: estado ?? 'sincronizado',
    mensagem,
    servidor: doServidor,
    excluido: !dados,
  }
}
