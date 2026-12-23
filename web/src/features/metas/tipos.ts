import type { Esquemas } from '@/lib/api'

export type TipoMeta = Esquemas['TipoMeta']

export const rotulosTipoMeta: Record<TipoMeta, string> = {
  categoria: 'Categoria',
  centro: 'Centro',
  projeto: 'Projeto',
  economia: 'Economia',
  investimento: 'Investimento',
}

export const opcoesTipoMeta = Object.entries(rotulosTipoMeta).map(([valor, rotulo]) => ({ valor, rotulo }))
