import { Button } from '@/components/ui/button'
import { Empty, EmptyContent, EmptyDescription, EmptyHeader, EmptyTitle } from '@/components/ui/empty'

export function PaginaErro() {
  return (
    <Empty className="min-h-svh">
      <EmptyHeader>
        <EmptyTitle>Algo deu errado</EmptyTitle>
        <EmptyDescription>Não foi possível abrir esta tela.</EmptyDescription>
      </EmptyHeader>
      <EmptyContent>
        <Button onClick={() => window.location.reload()}>Recarregar</Button>
      </EmptyContent>
    </Empty>
  )
}
