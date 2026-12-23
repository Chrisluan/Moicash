import { createContext, useContext } from 'react'
import type { Esquemas } from '@/lib/api'

type Perguntar = (entrada: Esquemas['LancamentoResumo']) => void

export const ContextoPergunta = createContext<Perguntar>(() => undefined)

export function usePerguntarTransferencia() {
  return useContext(ContextoPergunta)
}
