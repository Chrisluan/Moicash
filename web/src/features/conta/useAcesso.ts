import { usePerfil } from '@/features/conta/usePerfil'

export type Modulo = 'lancamentos' | 'cadastros' | 'metas' | 'relatorios'

export function usePodeEditar(modulo: Modulo) {
  const { data: perfil } = usePerfil()
  return perfil?.acessos[modulo] === 'escrita'
}
