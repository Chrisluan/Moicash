import type { RouteObject } from 'react-router'
import { Carregando } from '@/componentes/Estados'
import { PaginaEntrar } from '@/features/autenticacao/PaginaEntrar'
import { PaginaInicio } from '@/features/inicio/PaginaInicio'
import { Estrutura } from '@/layout/Estrutura'
import { PaginaErro } from '@/layout/PaginaErro'
import { PaginaNaoEncontrada } from '@/layout/PaginaNaoEncontrada'

export const rotas: RouteObject[] = [
  {
    ErrorBoundary: PaginaErro,
    HydrateFallback: Carregando,
    children: [
      { path: '/entrar', Component: PaginaEntrar },
      {
        path: '/cadastrar',
        lazy: async () => ({ Component: (await import('@/features/autenticacao/PaginaCadastrar')).PaginaCadastrar }),
      },
      {
        path: '/recuperar-senha',
        lazy: async () => ({ Component: (await import('@/features/autenticacao/PaginaRecuperarSenha')).PaginaRecuperarSenha }),
      },
      {
        path: '/redefinir-senha',
        lazy: async () => ({ Component: (await import('@/features/autenticacao/PaginaRedefinirSenha')).PaginaRedefinirSenha }),
      },
      {
        path: '/confirmar-email',
        lazy: async () => ({ Component: (await import('@/features/autenticacao/PaginaConfirmarEmail')).PaginaConfirmarEmail }),
      },
      {
        path: '/convite',
        lazy: async () => ({ Component: (await import('@/features/membros/PaginaConvite')).PaginaConvite }),
      },
      {
        path: '/',
        Component: Estrutura,
        children: [
          { index: true, Component: PaginaInicio },
          {
            path: 'lancamentos',
            lazy: async () => ({ Component: (await import('@/features/lancamentos/PaginaLancamentos')).PaginaLancamentos }),
          },
          {
            path: 'importar',
            lazy: async () => ({ Component: (await import('@/features/importacao/PaginaImportar')).PaginaImportar }),
          },
          {
            path: 'contas',
            lazy: async () => ({ Component: (await import('@/features/contas/PaginaContas')).PaginaContas }),
          },
          {
            path: 'contas/:id',
            lazy: async () => ({ Component: (await import('@/features/contas/PaginaExtrato')).PaginaExtrato }),
          },
          {
            path: 'contas/:id/conciliar',
            lazy: async () => ({ Component: (await import('@/features/contas/PaginaConciliar')).PaginaConciliar }),
          },
          {
            path: 'cartoes',
            lazy: async () => ({ Component: (await import('@/features/cartoes/PaginaCartoes')).PaginaCartoes }),
          },
          {
            path: 'cartoes/:id',
            lazy: async () => ({ Component: (await import('@/features/cartoes/PaginaCartao')).PaginaCartao }),
          },
          {
            path: 'posso-comprar',
            lazy: async () => ({ Component: (await import('@/features/simulacao/PaginaPossoComprar')).PaginaPossoComprar }),
          },
          {
            path: 'dicas',
            lazy: async () => ({ Component: (await import('@/features/dicas/PaginaDicas')).PaginaDicas }),
          },
          {
            path: 'transferencias',
            lazy: async () => ({ Component: (await import('@/features/transferencias/PaginaTransferencias')).PaginaTransferencias }),
          },
          {
            path: 'metas',
            lazy: async () => ({ Component: (await import('@/features/metas/PaginaMetas')).PaginaMetas }),
          },
          {
            path: 'investimentos/:visao?',
            lazy: async () => ({ Component: (await import('@/features/investimentos/PaginaInvestimentos')).PaginaInvestimentos }),
          },
          {
            path: 'relatorios/:relatorio?',
            lazy: async () => ({ Component: (await import('@/features/relatorios/PaginaRelatorios')).PaginaRelatorios }),
          },
          {
            path: 'recibos',
            lazy: async () => ({ Component: (await import('@/features/recibos/PaginaRecibos')).PaginaRecibos }),
          },
          {
            path: 'recibos/:id',
            lazy: async () => ({ Component: (await import('@/features/recibos/PaginaRecibo')).PaginaRecibo }),
          },
          {
            path: 'carne-leao',
            lazy: async () => ({ Component: (await import('@/features/impostos/PaginaCarneLeao')).PaginaCarneLeao }),
          },
          {
            path: 'negocio/:visao?',
            lazy: async () => ({ Component: (await import('@/features/negocio/PaginaNegocio')).PaginaNegocio }),
          },
          {
            path: 'propostas',
            lazy: async () => ({ Component: (await import('@/features/propostas/PaginaPropostas')).PaginaPropostas }),
          },
          {
            path: 'propostas/:id',
            lazy: async () => ({ Component: (await import('@/features/propostas/PaginaProposta')).PaginaProposta }),
          },
          {
            path: 'administracao',
            lazy: async () => ({ Component: (await import('@/features/administracao/PaginaAdministracao')).PaginaAdministracao }),
          },
          {
            path: 'cadastros/:recurso',
            lazy: async () => ({ Component: (await import('@/features/cadastros/PaginaCadastros')).PaginaCadastros }),
          },
          {
            path: 'membros',
            lazy: async () => ({ Component: (await import('@/features/membros/PaginaMembros')).PaginaMembros }),
          },
          {
            path: 'auditoria',
            lazy: async () => ({ Component: (await import('@/features/auditoria/PaginaAuditoria')).PaginaAuditoria }),
          },
          {
            path: 'conta',
            lazy: async () => ({ Component: (await import('@/features/conta/PaginaConta')).PaginaConta }),
          },
          { path: '*', Component: PaginaNaoEncontrada },
        ],
      },
    ],
  },
]
