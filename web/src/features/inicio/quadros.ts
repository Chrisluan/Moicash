import type { Quadro } from '@/features/avisos/usePreferencias'
import type { Modulo } from '@/features/conta/useAcesso'
import type { Periodo } from '@/features/inicio/usePeriodo'
import { deslocarMes, limitesDoMes } from '@/lib/formatos'

export const mesDe = (data: string) => data.slice(0, 7)
export const seisMesesAte = (ate: string): Periodo => ({
  de: limitesDoMes(deslocarMes(mesDe(ate), -5)).de,
  ate: limitesDoMes(mesDe(ate)).ate,
})
const entre = ({ de, ate }: Periodo) => `?de=${de}&ate=${ate}`

export const quadros: Record<Quadro, { titulo: string; modulos: Modulo[]; caminho: (periodo: Periodo) => string }> = {
  saldos: { titulo: 'Saldos', modulos: ['lancamentos'], caminho: () => '/contas' },
  pendencias: { titulo: 'A pagar e receber', modulos: ['lancamentos'], caminho: ({ ate }) => `/relatorios/pendencias?ate=${ate}` },
  faturas: { titulo: 'Faturas', modulos: ['lancamentos'], caminho: () => '/cartoes' },
  metas: { titulo: 'Metas', modulos: ['metas', 'relatorios'], caminho: ({ ate }) => `/metas?mes=${mesDe(ate)}` },
  evolucao: { titulo: 'Receitas e despesas', modulos: ['relatorios'], caminho: ({ ate }) => `/relatorios/evolucao${entre(seisMesesAte(ate))}` },
  categorias: { titulo: 'Gastos por categoria', modulos: ['relatorios'], caminho: (periodo) => `/relatorios/totais${entre(periodo)}` },
  transferencias: { titulo: 'Transferências programadas', modulos: ['lancamentos'], caminho: ({ ate }) => `/transferencias?mes=${mesDe(ate)}` },
  ganhos: { titulo: 'Ganhos por categoria', modulos: ['relatorios'], caminho: (periodo) => `/relatorios/totais${entre(periodo)}` },
}
