import {
  ArrowLeftRightIcon,
  BriefcaseBusinessIcon,
  ChartColumnIcon,
  CreditCardIcon,
  FileTextIcon,
  HistoryIcon,
  LandmarkIcon,
  LightbulbIcon,
  LayoutDashboardIcon,
  ReceiptTextIcon,
  RepeatIcon,
  ShieldCheckIcon,
  ShoppingCartIcon,
  TrendingUpIcon,
  type LucideIcon,
  TagsIcon,
  TargetIcon,
  UsersIcon,
  WalletIcon,
} from 'lucide-react'
import { NavLink, useLocation } from 'react-router'
import {
  Sidebar,
  SidebarContent,
  SidebarGroup,
  SidebarHeader,
  SidebarMenu,
  SidebarMenuButton,
  SidebarMenuItem,
  useSidebar,
} from '@/components/ui/sidebar'
import type { Modulo } from '@/features/conta/useAcesso'
import { SeletorEspaco } from '@/features/espacos/SeletorEspaco'
import { administra } from '@/features/membros/papeis'
import type { Esquemas } from '@/lib/api'

type Item = { titulo: string; caminho: string; Icone: LucideIcon; administrativo: boolean; empresarial?: boolean; modulo?: Modulo }

const administracao: Item = { titulo: 'Administração', caminho: '/administracao', Icone: ShieldCheckIcon, administrativo: false }

const itens: Item[] = [
  { titulo: 'Visão geral', caminho: '/', Icone: LayoutDashboardIcon, administrativo: false },
  { titulo: 'Lançamentos', caminho: '/lancamentos', Icone: ArrowLeftRightIcon, administrativo: false },
  { titulo: 'Contas', caminho: '/contas', Icone: WalletIcon, administrativo: false },
  { titulo: 'Cartões', caminho: '/cartoes', Icone: CreditCardIcon, administrativo: false },
  { titulo: 'Posso comprar?', caminho: '/posso-comprar', Icone: ShoppingCartIcon, administrativo: false, modulo: 'relatorios' },
  { titulo: 'Dicas', caminho: '/dicas', Icone: LightbulbIcon, administrativo: false, modulo: 'relatorios' },
  { titulo: 'Transferências', caminho: '/transferencias', Icone: RepeatIcon, administrativo: false, modulo: 'lancamentos' },
  { titulo: 'Metas', caminho: '/metas', Icone: TargetIcon, administrativo: false, modulo: 'metas' },
  { titulo: 'Investimentos', caminho: '/investimentos', Icone: TrendingUpIcon, administrativo: false, modulo: 'investimentos' },
  { titulo: 'Relatórios', caminho: '/relatorios', Icone: ChartColumnIcon, administrativo: false, modulo: 'relatorios' },
  { titulo: 'Negócio', caminho: '/negocio', Icone: BriefcaseBusinessIcon, administrativo: false, empresarial: true, modulo: 'relatorios' },
  { titulo: 'Propostas', caminho: '/propostas', Icone: FileTextIcon, administrativo: false, empresarial: true, modulo: 'lancamentos' },
  { titulo: 'Recibos', caminho: '/recibos', Icone: ReceiptTextIcon, administrativo: false, modulo: 'lancamentos' },
  { titulo: 'Carnê-leão', caminho: '/carne-leao', Icone: LandmarkIcon, administrativo: false, modulo: 'relatorios' },
  { titulo: 'Cadastros', caminho: '/cadastros/categorias', Icone: TagsIcon, administrativo: false },
  { titulo: 'Membros', caminho: '/membros', Icone: UsersIcon, administrativo: true },
  { titulo: 'Auditoria', caminho: '/auditoria', Icone: HistoryIcon, administrativo: true },
]

function estaAtivo(pathname: string, caminho: string) {
  return caminho === '/' ? pathname === '/' : pathname.startsWith(`/${caminho.split('/')[1]}`)
}

export function MenuLateral({ perfil }: { perfil: Esquemas['Perfil'] }) {
  const { pathname } = useLocation()
  const { setOpenMobile } = useSidebar()
  const administrador = administra(perfil.espacoAtual?.papel)

  return (
    <Sidebar collapsible="icon">
      <SidebarHeader className="h-14 justify-center border-b">
        <SeletorEspaco perfil={perfil} />
      </SidebarHeader>
      <SidebarContent>
        <SidebarGroup>
          <SidebarMenu>
            {(perfil.administrador ? [...itens, administracao] : itens)
              .filter(({ administrativo }) => administrador || !administrativo)
              .filter(({ empresarial }) => !empresarial || perfil.espacoAtual?.tipo === 'empresarial')
              .filter(({ modulo }) => !modulo || (perfil.acessos[modulo] ?? 'nenhum') !== 'nenhum')
              .map(({ titulo, caminho, Icone }) => (
                <SidebarMenuItem key={caminho}>
                  <SidebarMenuButton asChild isActive={estaAtivo(pathname, caminho)} tooltip={titulo}>
                    <NavLink to={caminho} onClick={() => setOpenMobile(false)}>
                      <Icone />
                      <span>{titulo}</span>
                    </NavLink>
                  </SidebarMenuButton>
                </SidebarMenuItem>
              ))}
          </SidebarMenu>
        </SidebarGroup>
      </SidebarContent>
    </Sidebar>
  )
}
