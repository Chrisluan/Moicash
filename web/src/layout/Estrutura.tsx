import { Navigate, Outlet, useLocation } from 'react-router'
import { SidebarInset, SidebarProvider, SidebarTrigger } from '@/components/ui/sidebar'
import { Carregando, Falha } from '@/componentes/Estados'
import { Sino } from '@/features/avisos/Sino'
import { semSessao, usePerfil } from '@/features/conta/usePerfil'
import { NovoLancamento } from '@/features/lancamentos/NovoLancamento'
import { ProvedorPergunta } from '@/features/transferencias/ProvedorPergunta'
import { MenuLateral } from '@/layout/MenuLateral'
import { MenuUsuario } from '@/layout/MenuUsuario'
import { SeletorTema } from '@/layout/SeletorTema'

export function Estrutura() {
  const { pathname } = useLocation()
  const { data: perfil, error, refetch } = usePerfil()

  if (semSessao(error)) return <Navigate to="/entrar" replace state={{ destino: pathname }} />
  if (!perfil) {
    return (
      <main className="mx-auto w-full max-w-2xl p-6">
        {error ? <Falha erro={error} aoTentar={() => void refetch()} /> : <Carregando />}
      </main>
    )
  }

  return (
    <ProvedorPergunta>
      <SidebarProvider>
        <div className="contents print:hidden">
          <MenuLateral perfil={perfil} />
        </div>
        <SidebarInset className="min-w-0">
          <header className="sticky top-0 z-10 flex h-14 items-center gap-2 border-b bg-background px-4 print:hidden">
            <SidebarTrigger />
            <div className="ml-auto flex items-center gap-2">
              {perfil.espacoAtual && <Sino />}
              <SeletorTema />
              <MenuUsuario nome={perfil.nome} />
              {perfil.acessos.lancamentos === 'escrita' && <NovoLancamento />}
            </div>
          </header>
          <div className="flex flex-1 flex-col gap-4 p-4 md:p-6">
            <Outlet />
          </div>
        </SidebarInset>
      </SidebarProvider>
    </ProvedorPergunta>
  )
}
