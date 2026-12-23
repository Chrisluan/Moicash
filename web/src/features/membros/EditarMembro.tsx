import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle, DialogTrigger } from '@/components/ui/dialog'
import { FieldGroup } from '@/components/ui/field'
import { AvisoErro } from '@/componentes/Estados'
import { CamposPapel } from '@/features/membros/CamposPapel'
import { type DadosPapel, esquemaPapel, semPermissoes } from '@/features/membros/esquemaPapel'
import type { Papel } from '@/features/membros/papeis'
import { api, type Esquemas, exigir } from '@/lib/api'

export function EditarMembro({ membro, autor }: { membro: Esquemas['MembroResumo']; autor: Papel }) {
  const [aberto, setAberto] = useState(false)
  return (
    <Dialog open={aberto} onOpenChange={setAberto}>
      <DialogTrigger asChild>
        <Button variant="outline" size="sm">
          Editar
        </Button>
      </DialogTrigger>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Editar acesso</DialogTitle>
          <DialogDescription>{membro.nome}</DialogDescription>
        </DialogHeader>
        <Formulario membro={membro} autor={autor} aoSalvar={() => setAberto(false)} />
      </DialogContent>
    </Dialog>
  )
}

type Propriedades = { membro: Esquemas['MembroResumo']; autor: Papel; aoSalvar: () => void }

function Formulario({ membro, autor, aoSalvar }: Propriedades) {
  const consultas = useQueryClient()
  const { control, handleSubmit } = useForm<DadosPapel>({
    resolver: zodResolver(esquemaPapel),
    defaultValues: { papel: membro.papel, contas: membro.contas, permissoes: { ...semPermissoes, ...membro.permissoes } },
  })
  const { mutate, error, isPending } = useMutation({
    mutationFn: (body: DadosPapel) =>
      exigir(
        api.PUT('/api/membros/{id}', {
          params: { path: { id: membro.id }, header: { 'If-Match': `"${membro.rev}"` } },
          body,
        }),
      ),
    onSuccess: async () => {
      aoSalvar()
      await consultas.invalidateQueries()
    },
  })

  return (
    <form noValidate onSubmit={handleSubmit((dados) => mutate(dados))}>
      <FieldGroup>
        <CamposPapel controle={control} autor={autor} />
        <AvisoErro erro={error} />
        <Button type="submit" disabled={isPending}>
          Salvar
        </Button>
      </FieldGroup>
    </form>
  )
}
