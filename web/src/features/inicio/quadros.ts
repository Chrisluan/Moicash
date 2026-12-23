import type { Quadro } from '@/features/avisos/usePreferencias'
import type { Modulo } from '@/features/conta/useAcesso'

export const quadros: Record<Quadro, { titulo: string; modulos: Modulo[]; caminho: string }> = {
  saldos: { titulo: 'Saldos', modulos: ['lancamentos'], caminho: '/contas' },
  pendencias: { titulo: 'A pagar e receber', modulos: ['lancamentos'], caminho: '/relatorios/pendencias' },
  faturas: { titulo: 'Faturas', modulos: ['lancamentos'], caminho: '/cartoes' },
  metas: { titulo: 'Metas', modulos: ['metas', 'relatorios'], caminho: '/metas' },
  evolucao: { titulo: 'Receitas e despesas', modulos: ['relatorios'], caminho: '/relatorios/evolucao' },
  categorias: { titulo: 'Gastos por categoria', modulos: ['relatorios'], caminho: '/relatorios/totais' },
}
