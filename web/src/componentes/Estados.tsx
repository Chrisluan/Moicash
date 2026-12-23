import { CloudOffIcon } from 'lucide-react'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Empty, EmptyContent, EmptyDescription, EmptyHeader, EmptyMedia, EmptyTitle } from '@/components/ui/empty'
import { Skeleton } from '@/components/ui/skeleton'
import { mensagemDe } from '@/lib/api'

export function Carregando() {
  return (
    <div role="status" aria-label="Carregando" className="flex flex-col gap-3">
      <Skeleton className="h-16" />
      <Skeleton className="h-16" />
      <Skeleton className="h-16" />
    </div>
  )
}

export function Vazio({ titulo, descricao }: { titulo: string; descricao: string }) {
  return (
    <Empty className="border">
      <EmptyHeader>
        <EmptyTitle>{titulo}</EmptyTitle>
        <EmptyDescription>{descricao}</EmptyDescription>
      </EmptyHeader>
    </Empty>
  )
}

export function Falha({ erro, aoTentar }: { erro: unknown; aoTentar: () => void }) {
  return (
    <Empty className="border" role="alert">
      <EmptyHeader>
        <EmptyMedia variant="icon">
          <CloudOffIcon />
        </EmptyMedia>
        <EmptyTitle>Não foi possível carregar</EmptyTitle>
        <EmptyDescription>{mensagemDe(erro)}</EmptyDescription>
      </EmptyHeader>
      <EmptyContent>
        <Button onClick={aoTentar}>Tentar novamente</Button>
      </EmptyContent>
    </Empty>
  )
}

export function AvisoErro({ erro }: { erro: unknown }) {
  if (!erro) return null
  return (
    <Alert variant="destructive">
      <AlertDescription>{mensagemDe(erro)}</AlertDescription>
    </Alert>
  )
}
