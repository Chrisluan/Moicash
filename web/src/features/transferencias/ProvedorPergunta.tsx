import { useMutation } from '@tanstack/react-query'
import { type ReactNode, useCallback } from 'react'
import { toast } from 'sonner'
import { JanelaPergunta } from '@/features/transferencias/JanelaPergunta'
import { ContextoPergunta } from '@/features/transferencias/pergunta'
import { api, type Esquemas, exigir, mensagemDe } from '@/lib/api'

type Entrada = Esquemas['LancamentoResumo']

async function buscarSugestoes(entrada: Entrada) {
  const sugestoes = await exigir(api.GET('/api/lancamentos/{id}/transferencias', { params: { path: { id: entrada.id } } }))
  return { entrada, sugestoes }
}

export function ProvedorPergunta({ children }: { children: ReactNode }) {
  const { data, mutate, reset } = useMutation({
    mutationFn: buscarSugestoes,
    onError: (erro) => toast.error(mensagemDe(erro)),
  })
  const perguntar = useCallback(
    (entrada: Entrada) => {
      if (entrada.itens.some(({ tipo }) => tipo === 'receita')) mutate(entrada)
    },
    [mutate],
  )

  return (
    <ContextoPergunta value={perguntar}>
      {children}
      {data && data.sugestoes.length > 0 && <JanelaPergunta key={data.entrada.id} {...data} aoFechar={reset} />}
    </ContextoPergunta>
  )
}
