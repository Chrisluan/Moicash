import type { Esquemas } from '@/lib/api'

export type Papel = Esquemas['Papel']
export type Nivel = Esquemas['NivelAcesso']

export const rotulosPapel: Record<Papel, string> = {
  dono: 'Dono',
  admin: 'Administrador',
  editor: 'Editor',
  leitor: 'Leitor',
  personalizado: 'Personalizado',
}

export const rotulosNivel: Record<Nivel, string> = { nenhum: 'Sem acesso', leitura: 'Ver', escrita: 'Editar' }

export const rotulosModulo = {
  lancamentos: 'Lançamentos',
  cadastros: 'Cadastros',
  cartoes: 'Cartões',
  metas: 'Metas',
  relatorios: 'Relatórios',
  ferramentas: 'Ferramentas',
  investimentos: 'Investimentos',
}

export const papeis = Object.keys(rotulosPapel) as Papel[]
export const niveis = Object.keys(rotulosNivel) as Nivel[]
export const modulos = Object.keys(rotulosModulo) as (keyof typeof rotulosModulo)[]

export function administra(papel: Papel | undefined) {
  return papel === 'dono' || papel === 'admin'
}

export function papeisAtribuiveis(papel: Papel) {
  return papeis.filter((p) => papel === 'dono' || p !== 'dono')
}
