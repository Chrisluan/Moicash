import { usePerfil } from '@/features/conta/usePerfil'

export type Modulo = 'lancamentos' | 'cadastros' | 'metas' | 'relatorios' | 'investimentos'

export function usePodeEditar(modulo: Modulo) {
  const { data: perfil } = usePerfil()
  return perfil?.acessos[modulo] === 'escrita'
}

export function usePodeVer(modulo: Modulo) {
  const { data: perfil } = usePerfil()
  return perfil !== undefined && (perfil.acessos[modulo] ?? 'nenhum') !== 'nenhum'
}
