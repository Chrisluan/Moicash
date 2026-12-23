import { useEffect } from 'react'

const SELETOR_BLOQUEIO = 'input, textarea, select, [contenteditable="true"], [role="dialog"], [role="menu"]'

function deveIgnorar(evento: KeyboardEvent) {
  const emOutroControle = evento.target instanceof Element && evento.target.closest(SELETOR_BLOQUEIO) !== null
  return evento.repeat || evento.ctrlKey || evento.metaKey || evento.altKey || emOutroControle
}

export function useAtalho(tecla: string, acao: () => void) {
  useEffect(() => {
    const aoPressionar = (evento: KeyboardEvent) => {
      if (evento.key.toLowerCase() !== tecla || deveIgnorar(evento)) return
      evento.preventDefault()
      acao()
    }
    window.addEventListener('keydown', aoPressionar)
    return () => window.removeEventListener('keydown', aoPressionar)
  }, [tecla, acao])
}
