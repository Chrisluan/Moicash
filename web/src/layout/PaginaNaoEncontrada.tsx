import { Link } from 'react-router'
import { Button } from '@/components/ui/button'
import { Empty, EmptyContent, EmptyDescription, EmptyHeader, EmptyTitle } from '@/components/ui/empty'

export function PaginaNaoEncontrada() {
  return (
    <Empty>
      <EmptyHeader>
        <EmptyTitle>Página não encontrada</EmptyTitle>
        <EmptyDescription>Confira o endereço ou volte para a visão geral.</EmptyDescription>
      </EmptyHeader>
      <EmptyContent>
        <Button asChild>
          <Link to="/">Ir para a visão geral</Link>
        </Button>
      </EmptyContent>
    </Empty>
  )
}
