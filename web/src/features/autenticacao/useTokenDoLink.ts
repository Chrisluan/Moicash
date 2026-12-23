import { useState } from 'react'
import { useLocation } from 'react-router'

export function useTokenDoLink() {
  const { hash } = useLocation()
  const [token] = useState(() => hash.slice(1))
  return token
}
