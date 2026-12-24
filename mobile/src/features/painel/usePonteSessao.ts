import { useMemo } from 'react'
import { lerEstado } from '@/dados/lancamentos'
import { selecionarEspaco } from '@/dados/sincronizar'
import type { Atendentes } from '@/features/painel/mensagens'
import { ErroApi, type Esquemas } from '@/lib/api'
import { SERVIDOR } from '@/lib/servidor'
import { useSessao } from '@/sessao/Sessao'

type DaSessao = Pick<Atendentes, 'acesso' | 'entrar' | 'trocarEspaco' | 'conferirEspaco' | 'mudou'>

export function usePonteSessao(): DaSessao {
  const { aberta, entrar, trocarEspaco, sincronizarAgora } = useSessao()

  return useMemo(() => {
    let espaco: Promise<void> | undefined
    const perfilDe = () => aberta!.pedir<Esquemas['Perfil']>('GET', '/api/eu')

    const conferirEspaco = async () => {
      const { espacoAtual } = await perfilDe()
      if (espacoAtual && espacoAtual.id !== aberta!.salva.tenantId) await trocarEspaco(espacoAtual)
    }

    const garantirEspaco = async () => {
      try {
        await selecionarEspaco(aberta!.pedir, aberta!.salva.tenantId)
      } catch (erro) {
        if (!(erro instanceof ErroApi && erro.status === 404)) throw erro
        await conferirEspaco()
      }
    }

    return {
      conferirEspaco,
      mudou: sincronizarAgora,
      acesso: async ({ usado }) => {
        if (!aberta) throw new ErroApi(401, 'nao_autenticado', 'Entre para continuar')
        try {
          espaco ??= garantirEspaco()
          await espaco
          return await aberta.pedir.acesso(usado)
        } catch (erro) {
          espaco = undefined
          if (erro instanceof ErroApi && erro.status === 401) sincronizarAgora()
          throw erro
        }
      },
      entrar: ({ dados: { email, senha, codigoMfa } }) => {
        if (aberta && aberta.salva.email.toLowerCase() !== email.trim().toLowerCase()) {
          throw new ErroApi(409, 'outra_conta', `Este aparelho está com a conta ${aberta.salva.email}. Saia dela antes de entrar com outra`)
        }
        return entrar({ servidor: aberta?.salva.servidor ?? SERVIDOR, email: email.trim(), senha, codigoMfa: codigoMfa || undefined })
      },
      trocarEspaco: async ({ espacoId }) => {
        const { pendentes, atencao } = await lerEstado(aberta!.banco)
        if (pendentes + atencao > 0) throw new ErroApi(409, 'envios_pendentes', 'Envie antes o que falta deste aparelho')
        const escolhido = (await perfilDe()).espacos.find(({ id }) => id === espacoId)
        if (!escolhido) throw new ErroApi(404, 'nao_encontrado', 'Este espaço não está mais disponível para você')
        await trocarEspaco(escolhido)
      },
    }
  }, [aberta, entrar, trocarEspaco, sincronizarAgora])
}
