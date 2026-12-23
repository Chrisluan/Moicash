import { z } from 'zod'
import type { Lancamento } from '@/features/lancamentos/useLancamentos'
import type { Esquemas } from '@/lib/api'
import { deslocarMes, formatarMesCurto, hojeIso } from '@/lib/formatos'

const MESES_ANTES = 2
const MESES_DEPOIS = 6

const item = z.object({
  tipo: z.enum(['receita', 'despesa']),
  valor: z.number().positive('Informe o valor'),
  categoriaId: z.string(),
  centroId: z.string(),
  projetoId: z.string(),
})

export const esquemaLancamento = z
  .object({
    transferencia: z.boolean(),
    descricao: z.string().trim().min(1, 'Informe a descrição').max(200, 'Use até 200 caracteres'),
    contaId: z.string().min(1, 'Escolha a conta'),
    contaDestinoId: z.string(),
    fatura: z.string(),
    valorDestino: z.number(),
    itens: z.array(item).min(1),
    dataPrevista: z.string().min(1, 'Informe a data'),
    confirmado: z.boolean(),
    dataEfetiva: z.string(),
    dataCompetencia: z.string(),
    contatoId: z.string(),
    formaPagamento: z.string(),
    tagIds: z.array(z.string()),
    observacao: z.string().max(2000, 'Use até 2000 caracteres'),
    repetir: z.enum(['nao', 'parcelada', 'fixa']),
    frequencia: z.string(),
    parcelas: z.string(),
    fimDeSemana: z.string(),
    escopo: z.enum(['este', 'esteEProximos', 'todos']),
  })
  .refine((dados) => !dados.transferencia || dados.contaDestinoId, {
    path: ['contaDestinoId'],
    message: 'Escolha a conta de destino',
  })
  .refine((dados) => dados.repetir !== 'parcelada' || /^\d{1,3}$/.test(dados.parcelas), {
    path: ['parcelas'],
    message: 'Informe o número de parcelas',
  })

export type FormularioLancamento = z.infer<typeof esquemaLancamento>

export const itemVazio: FormularioLancamento['itens'][number] = {
  tipo: 'despesa',
  valor: 0,
  categoriaId: '',
  centroId: '',
  projetoId: '',
}

export function opcoesFatura(data: string, escolhida: string) {
  const inicio = (data || hojeIso()).slice(0, 7)
  const meses = Array.from({ length: MESES_ANTES + MESES_DEPOIS + 1 }, (_, indice) => `${deslocarMes(inicio, indice - MESES_ANTES)}-01`)
  return [...new Set([...meses, ...(escolhida ? [escolhida] : [])])]
    .toSorted()
    .map((mes) => ({ valor: mes, rotulo: formatarMesCurto(mes) }))
}

export function valoresDe(lancamento: Lancamento | undefined, clonar: boolean, contaPadrao: string): FormularioLancamento {
  const hoje = hojeIso()
  const primeiro = lancamento?.itens[0]
  const dataPrevista = !lancamento || clonar ? hoje : lancamento.dataPrevista
  return {
    transferencia: primeiro?.tipo === 'transferencia',
    descricao: lancamento?.descricao ?? '',
    contaId: lancamento?.contaId ?? contaPadrao,
    contaDestinoId: primeiro?.contaDestinoId ?? '',
    fatura: (!clonar && lancamento?.fatura?.escolhida && lancamento.fatura.competencia) || '',
    valorDestino: primeiro?.valorDestinoCentavos ?? 0,
    itens: lancamento?.itens.map((i) => ({
      tipo: i.tipo === 'receita' ? 'receita' : 'despesa',
      valor: Math.abs(i.valorCentavos),
      categoriaId: i.categoriaId ?? '',
      centroId: i.centroId ?? '',
      projetoId: i.projetoId ?? '',
    })) ?? [itemVazio],
    dataPrevista,
    confirmado: !clonar && Boolean(lancamento?.dataEfetiva),
    dataEfetiva: (!clonar && lancamento?.dataEfetiva) || hoje,
    dataCompetencia: !lancamento || clonar || lancamento.dataCompetencia === dataPrevista ? '' : lancamento.dataCompetencia,
    contatoId: lancamento?.contatoId ?? '',
    formaPagamento: lancamento?.formaPagamento ?? '',
    tagIds: lancamento?.tagIds ?? [],
    observacao: lancamento?.observacao ?? '',
    repetir: 'nao',
    frequencia: 'mensal',
    parcelas: '',
    fimDeSemana: 'manter',
    escopo: 'este',
  }
}

export function comoDados(dados: FormularioLancamento, moedasDiferentes: boolean, noCartao: boolean): Esquemas['DadosLancamento'] {
  return {
    contaId: dados.contaId,
    descricao: dados.descricao,
    dataPrevista: dados.dataPrevista,
    dataEfetiva: dados.confirmado ? dados.dataEfetiva || dados.dataPrevista : null,
    dataCompetencia: dados.dataCompetencia || null,
    contatoId: dados.contatoId || null,
    formaPagamento: (dados.formaPagamento || null) as Esquemas['DadosLancamento']['formaPagamento'],
    observacao: dados.observacao || null,
    tagIds: dados.tagIds,
    escopo: dados.escopo,
    fatura: (noCartao && dados.fatura) || null,
    itens: dados.itens.map((i) => ({
      tipo: dados.transferencia ? 'transferencia' : i.tipo,
      valorCentavos: !dados.transferencia && i.tipo === 'receita' ? i.valor : -i.valor,
      categoriaId: dados.transferencia ? null : i.categoriaId || null,
      centroId: i.centroId || null,
      projetoId: i.projetoId || null,
      contaDestinoId: dados.transferencia ? dados.contaDestinoId : null,
      valorDestinoCentavos: dados.transferencia && moedasDiferentes ? dados.valorDestino : null,
    })),
    recorrencia:
      dados.repetir === 'nao'
        ? null
        : {
            tipo: dados.repetir,
            frequencia: dados.frequencia as Esquemas['Frequencia'],
            parcelas: dados.repetir === 'parcelada' ? Number(dados.parcelas) : null,
            fimDeSemana: dados.fimDeSemana as Esquemas['AjusteFimDeSemana'],
          },
  }
}
