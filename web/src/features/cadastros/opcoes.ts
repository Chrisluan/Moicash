import type { Opcao } from '@/componentes/Seletor'
import type { Resumo } from '@/features/cadastros/recursos'

type Simples = { id: string; nome: string; arquivada: boolean }

export function opcoesDe(lista: Simples[] | undefined, manter: string[] = []): Opcao[] {
  return (lista ?? [])
    .filter(({ id, arquivada }) => !arquivada || manter.includes(id))
    .map(({ id, nome }) => ({ valor: id, rotulo: nome }))
}

export function nomeCompleto(categoria: Resumo<'categorias'>, porId: Map<string, Resumo<'categorias'>>): string {
  const pai = categoria.paiId ? porId.get(categoria.paiId) : undefined
  return pai ? `${nomeCompleto(pai, porId)} › ${categoria.nome}` : categoria.nome
}

export function opcoesCategoria(
  lista: Resumo<'categorias'>[] | undefined,
  tipo: string,
  manter: string[] = [],
): Opcao[] {
  const porId = new Map((lista ?? []).map((categoria) => [categoria.id, categoria]))
  return (lista ?? [])
    .filter((categoria) => categoria.tipo === tipo && (!categoria.arquivada || manter.includes(categoria.id)))
    .map((categoria) => ({ valor: categoria.id, rotulo: nomeCompleto(categoria, porId) }))
    .toSorted((a, b) => a.rotulo.localeCompare(b.rotulo, 'pt-BR'))
}
