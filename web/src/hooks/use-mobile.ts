import { useSyncExternalStore } from 'react'

const CONSULTA_MOBILE = '(max-width: 767px)'

function observar(aoMudar: () => void) {
  const consulta = window.matchMedia(CONSULTA_MOBILE)
  consulta.addEventListener('change', aoMudar)
  return () => consulta.removeEventListener('change', aoMudar)
}

export function useIsMobile() {
  return useSyncExternalStore(observar, () => window.matchMedia(CONSULTA_MOBILE).matches)
}
