import { Vazio } from '@/componentes/Estados'
import { usePerfil } from '@/features/conta/usePerfil'

export function PaginaInicio() {
  const { data: perfil } = usePerfil()
  return (
    <>
      <h1 className="text-2xl font-semibold tracking-tight">Visão geral</h1>
      {perfil?.espacoAtual ? (
        <Vazio titulo="Nenhum dado por aqui" descricao="Seus saldos e vencimentos vão aparecer nesta tela." />
      ) : (
        <Vazio titulo="Selecione um espaço" descricao="Escolha ou crie um espaço no menu lateral para continuar." />
      )}
    </>
  )
}
