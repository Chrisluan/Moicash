import { PlusIcon } from 'lucide-react'
import { useCallback, useState } from 'react'
import { Button } from '@/components/ui/button'
import { JanelaLancamento } from '@/features/lancamentos/JanelaLancamento'
import { useAtalho } from '@/features/lancamentos/useAtalho'

export function NovoLancamento() {
  const [aberto, setAberto] = useState(false)
  const abrir = useCallback(() => setAberto(true), [])
  useAtalho('n', abrir)

  return (
    <>
      <Button aria-keyshortcuts="N" onClick={abrir}>
        <PlusIcon />
        Novo lançamento
      </Button>
      <JanelaLancamento aberta={aberto} aoMudar={setAberto} />
    </>
  )
}
