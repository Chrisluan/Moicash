import { useQueryClient } from '@tanstack/react-query'
import { useLocation, useNavigate } from 'react-router'

export function useAposEntrar() {
  const consultas = useQueryClient()
  const navegar = useNavigate()
  const { state } = useLocation()
  const destino: string = state?.destino ?? '/'

  return () => {
    consultas.clear()
    void navegar(destino, { replace: true })
  }
}
