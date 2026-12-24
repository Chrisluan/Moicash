import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { listarAnexosParaEnviar } from '@/dados/anexos'
import type { Banco } from '@/dados/banco'
import { buscarLancamento, lerEstado, listarCadastro, listarPendencias, listarPeriodo } from '@/dados/lancamentos'
import type { Esquemas } from '@/lib/api'
import { limitesDoMes } from '@/lib/formatos'
import { useAberta, useSessao } from '@/sessao/Sessao'

export function usePeriodo(mes: string) {
  const { banco } = useAberta()
  const { de, ate } = limitesDoMes(mes)
  return useQuery({ queryKey: ['periodo', mes], queryFn: () => listarPeriodo(banco, de, ate) })
}

export function useLancamento(id: string | undefined) {
  const { banco } = useAberta()
  return useQuery({ queryKey: ['lancamento', id ?? ''], queryFn: () => (id ? buscarLancamento(banco, id) : null) })
}

export function usePendencias() {
  const { banco } = useAberta()
  return useQuery({ queryKey: ['pendencias'], queryFn: () => listarPendencias(banco) })
}

export function useAnexosParaEnviar() {
  const { banco } = useAberta()
  return useQuery({ queryKey: ['anexos-para-enviar'], queryFn: () => listarAnexosParaEnviar(banco) })
}

export function useEstado() {
  const { banco } = useAberta()
  return useQuery({ queryKey: ['estado'], queryFn: () => lerEstado(banco) }).data
}

export function useCadastros() {
  const { banco } = useAberta()
  return useQuery({
    queryKey: ['cadastros'],
    queryFn: async () => ({
      contas: await listarCadastro<Esquemas['ContaResumo']>(banco, 'conta'),
      categorias: await listarCadastro<Esquemas['CategoriaResumo']>(banco, 'categoria'),
      contatos: await listarCadastro<Esquemas['ContatoResumo']>(banco, 'contato'),
    }),
  })
}

export function useGravar<T = void>(acao: (banco: Banco, dados: T) => Promise<unknown>, aoTerminar?: () => void) {
  const consultas = useQueryClient()
  const { sincronizarAgora } = useSessao()
  const { banco } = useAberta()
  return useMutation({
    mutationFn: (dados: T) => acao(banco, dados),
    onSuccess: async () => {
      sincronizarAgora()
      aoTerminar?.()
      await consultas.invalidateQueries()
    },
  })
}
