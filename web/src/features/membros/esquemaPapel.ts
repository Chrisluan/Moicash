import { z } from 'zod'
import { niveis, papeis } from '@/features/membros/papeis'

const nivel = z.enum(niveis)

export const esquemaPapel = z.object({
  papel: z.enum(papeis),
  contas: z.record(z.string(), nivel).nullable(),
  permissoes: z.object({
    lancamentos: nivel,
    cadastros: nivel,
    cartoes: nivel,
    metas: nivel,
    relatorios: nivel,
    ferramentas: nivel,
    investimentos: nivel,
  }),
})

export type DadosPapel = z.infer<typeof esquemaPapel>

export const semPermissoes: DadosPapel['permissoes'] = {
  lancamentos: 'nenhum',
  cadastros: 'nenhum',
  cartoes: 'nenhum',
  metas: 'nenhum',
  relatorios: 'nenhum',
  ferramentas: 'nenhum',
  investimentos: 'nenhum',
}
