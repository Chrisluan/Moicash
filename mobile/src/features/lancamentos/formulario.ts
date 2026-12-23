import { z } from 'zod'
import { comoDados, type DadosLancamento, type Lancamento } from '@/dados/lancamentos'
import type { Opcao } from '@/componentes/Seletor'
import { formatarData, hojeIso, lerData } from '@/lib/formatos'

export type Tipo = 'despesa' | 'receita' | 'transferencia'

const data = z.string().refine((texto) => lerData(texto) !== null, 'Informe uma data como 31/12/2026')

const esquema = z
  .object({
    tipo: z.enum(['despesa', 'receita', 'transferencia']),
    dividido: z.boolean(),
    valor: z.number(),
    descricao: z.string().trim().min(1, 'Informe a descrição').max(200, 'Use até 200 caracteres'),
    contaId: z.string().min(1, 'Escolha a conta'),
    contaDestinoId: z.string(),
    moedasDiferentes: z.boolean(),
    valorDestino: z.number(),
    categoriaId: z.string(),
    contatoId: z.string(),
    dataPrevista: data,
    confirmado: z.boolean(),
    dataEfetiva: data,
    observacao: z.string().max(2000, 'Use até 2000 caracteres'),
    repetir: z.enum(['nao', 'parcelada', 'fixa']),
    parcelas: z.string(),
  })
  .refine((dados) => dados.dividido || dados.valor > 0, { path: ['valor'], message: 'Informe o valor' })
  .refine((dados) => dados.tipo !== 'transferencia' || dados.contaDestinoId, {
    path: ['contaDestinoId'],
    message: 'Escolha a conta de destino',
  })
  .refine((dados) => dados.tipo !== 'transferencia' || dados.contaDestinoId !== dados.contaId, {
    path: ['contaDestinoId'],
    message: 'Escolha uma conta diferente da origem',
  })
  .refine((dados) => dados.tipo !== 'transferencia' || !dados.moedasDiferentes || dados.valorDestino > 0, {
    path: ['valorDestino'],
    message: 'Informe o valor que chega',
  })
  .refine((dados) => dados.repetir !== 'parcelada' || Number(dados.parcelas) >= 2, {
    path: ['parcelas'],
    message: 'Informe 2 parcelas ou mais',
  })

export type Valores = z.infer<typeof esquema>
export type Erros = Partial<Record<keyof Valores, string>>

export const opcoesTipo: Opcao[] = [
  { valor: 'despesa', rotulo: 'Despesa' },
  { valor: 'receita', rotulo: 'Receita' },
  { valor: 'transferencia', rotulo: 'Transferência' },
]

export const opcoesRepetir: Opcao[] = [
  { valor: 'nao', rotulo: 'Não repetir' },
  { valor: 'parcelada', rotulo: 'Parcelado, todo mês' },
  { valor: 'fixa', rotulo: 'Fixo, todo mês' },
]

export function valoresDe(lancamento: Lancamento | undefined, contaPadrao: string): Valores {
  const item = lancamento?.itens[0]
  const hoje = hojeIso()
  return {
    tipo: item?.tipo ?? 'despesa',
    dividido: (lancamento?.itens.length ?? 1) > 1,
    valor: Math.abs(lancamento?.valorCentavos ?? 0),
    descricao: lancamento?.descricao ?? '',
    contaId: lancamento?.contaId ?? contaPadrao,
    contaDestinoId: item?.contaDestinoId ?? '',
    moedasDiferentes: false,
    valorDestino: item?.valorDestinoCentavos ?? 0,
    categoriaId: item?.categoriaId ?? '',
    contatoId: lancamento?.contatoId ?? '',
    dataPrevista: formatarData(lancamento?.dataPrevista ?? hoje),
    confirmado: Boolean(lancamento?.dataEfetiva),
    dataEfetiva: formatarData(lancamento?.dataEfetiva ?? hoje),
    observacao: lancamento?.observacao ?? '',
    repetir: 'nao',
    parcelas: '',
  }
}

export function validar(valores: Valores): Erros {
  const lido = esquema.safeParse(valores)
  if (lido.success) return {}
  const erros: Erros = {}
  for (const { path, message } of lido.error.issues) erros[path[0] as keyof Valores] ??= message
  return erros
}

export function dadosDe(valores: Valores, anterior?: Lancamento): DadosLancamento {
  const base = anterior ? comoDados(anterior) : undefined
  const transferencia = valores.tipo === 'transferencia'
  const primeiro = base?.itens[0]
  return {
    ...base,
    contaId: valores.contaId,
    descricao: valores.descricao.trim(),
    dataPrevista: lerData(valores.dataPrevista)!,
    dataEfetiva: valores.confirmado ? lerData(valores.dataEfetiva) : null,
    contatoId: valores.contatoId || null,
    observacao: valores.observacao.trim() || null,
    fatura: base && anterior?.contaId === valores.contaId ? base.fatura : null,
    itens:
      valores.dividido && base
        ? base.itens
        : [
            {
              tipo: valores.tipo,
              valorCentavos: valores.tipo === 'receita' ? valores.valor : -valores.valor,
              categoriaId: transferencia ? null : valores.categoriaId || null,
              centroId: primeiro?.centroId ?? null,
              projetoId: primeiro?.projetoId ?? null,
              contaDestinoId: transferencia ? valores.contaDestinoId : null,
              valorDestinoCentavos: transferencia && valores.moedasDiferentes ? valores.valorDestino : null,
            },
          ],
    recorrencia:
      valores.repetir === 'nao'
        ? null
        : {
            tipo: valores.repetir,
            frequencia: 'mensal',
            parcelas: valores.repetir === 'parcelada' ? Number(valores.parcelas) : null,
            fimDeSemana: 'manter',
          },
  }
}
