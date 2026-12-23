import { usePerfil } from '@/features/conta/usePerfil'

export function usePodeEditar(modulo: 'lancamentos' | 'cadastros') {
  const { data: perfil } = usePerfil()
  return perfil?.acessos[modulo] === 'escrita'
}
