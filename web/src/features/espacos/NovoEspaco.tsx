import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { useNavigate } from 'react-router'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { FieldGroup } from '@/components/ui/field'
import { CampoOpcoes } from '@/componentes/CampoOpcoes'
import { CampoTexto } from '@/componentes/CampoTexto'
import { AvisoErro } from '@/componentes/Estados'
import { textoObrigatorio } from '@/features/autenticacao/esquemas'
import { opcoesTipo, tipoEspaco } from '@/features/espacos/tipos'
import { api, exigir } from '@/lib/api'

const esquema = z.object({ nome: textoObrigatorio('Dê um nome ao espaço'), tipo: tipoEspaco })

type Dados = z.infer<typeof esquema>

export function NovoEspaco({ aberto, aoMudar }: { aberto: boolean; aoMudar: (aberto: boolean) => void }) {
  const consultas = useQueryClient()
  const navegar = useNavigate()
  const { control, handleSubmit, reset } = useForm<Dados>({
    resolver: zodResolver(esquema),
    defaultValues: { nome: '', tipo: 'pessoal' },
  })
  const { mutate, error, isPending } = useMutation({
    mutationFn: (body: Dados) => exigir(api.POST('/api/espacos', { body })),
    onSuccess: async () => {
      aoMudar(false)
      reset()
      await navegar('/')
      await consultas.resetQueries()
    },
  })

  return (
    <Dialog open={aberto} onOpenChange={aoMudar}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Novo espaço</DialogTitle>
          <DialogDescription>Cada espaço tem lançamentos e membros próprios.</DialogDescription>
        </DialogHeader>
        <form noValidate onSubmit={handleSubmit((dados) => mutate(dados))}>
          <FieldGroup>
            <CampoTexto controle={control} nome="nome" rotulo="Nome" />
            <CampoOpcoes controle={control} nome="tipo" rotulo="Tipo" opcoes={opcoesTipo} />
            <AvisoErro erro={error} />
            <Button type="submit" disabled={isPending}>
              Criar espaço
            </Button>
          </FieldGroup>
        </form>
      </DialogContent>
    </Dialog>
  )
}
