import { useState } from 'react'
import { useCadastro } from '@/features/cadastros/recursos'
import { usePerfil } from '@/features/conta/usePerfil'

/** Contas somadas no gráfico. A escolha fica neste navegador, separada por espaço. */
export function useContasDoGrafico(moeda: string) {
  const { data: perfil } = usePerfil()
  const { data: contas } = useCadastro('contas')
  const chave = `grafico-contas:${perfil?.espacoAtual?.id}`
  const [salvas, setSalvas] = useState(() => ler(chave))

  const opcoes = (contas ?? []).filter((conta) => conta.tipo !== 'cartao' && !conta.arquivada && conta.moeda === moeda)
  const padrao = opcoes.filter(({ incluirNoTotal }) => incluirNoTotal).map(({ id }) => id)
  const validas = opcoes.filter(({ id }) => salvas.includes(id)).map(({ id }) => id)
  const marcadas = validas.length > 0 ? validas : padrao

  const alternar = (id: string) => {
    const novas = marcadas.includes(id) ? marcadas.filter((outra) => outra !== id) : [...marcadas, id]
    const ehPadrao = novas.length === padrao.length && novas.every((nova) => padrao.includes(nova))
    const guardar = ehPadrao ? [] : novas
    localStorage.setItem(chave, JSON.stringify(guardar))
    setSalvas(guardar)
  }

  // Sem escolha própria nada é enviado, e o servidor usa as contas que entram no total.
  return { opcoes, marcadas, alternar, escolhidas: validas.length > 0 ? validas : undefined }
}

function ler(chave: string): string[] {
  try {
    const salvo: unknown = JSON.parse(localStorage.getItem(chave) ?? '[]')
    return Array.isArray(salvo) ? salvo.filter((id) => typeof id === 'string') : []
  } catch {
    return []
  }
}
