import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { UserPlusIcon } from 'lucide-react'
import { useState } from 'react'
import { type Control, useForm } from 'react-hook-form'
import { toast } from 'sonner'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle, DialogTrigger } from '@/components/ui/dialog'
import { FieldGroup } from '@/components/ui/field'
import { Input } from '@/components/ui/input'
import { CampoTexto } from '@/componentes/CampoTexto'
import { AvisoErro } from '@/componentes/Estados'
import { email } from '@/features/autenticacao/esquemas'
import { CamposPapel } from '@/features/membros/CamposPapel'
import { type DadosPapel, esquemaPapel, semPermissoes } from '@/features/membros/esquemaPapel'
import type { Papel } from '@/features/membros/papeis'
import { api, type Esquemas, exigir } from '@/lib/api'

const esquema = esquemaPapel.extend({ email })

type Dados = z.infer<typeof esquema>

export function NovoConvite({ autor }: { autor: Papel }) {
  const [aberto, setAberto] = useState(false)
  return (
    <Dialog open={aberto} onOpenChange={setAberto}>
      <DialogTrigger asChild>
        <Button variant="outline">
          <UserPlusIcon />
          Convidar
        </Button>
      </DialogTrigger>
      <DialogContent>
        <Conteudo autor={autor} />
      </DialogContent>
    </Dialog>
  )
}

function Conteudo({ autor }: { autor: Papel }) {
  const consultas = useQueryClient()
  const { control, handleSubmit } = useForm<Dados>({
    resolver: zodResolver(esquema),
    defaultValues: { email: '', papel: 'leitor', contas: null, permissoes: semPermissoes },
  })
  const { mutate, data, error, isPending } = useMutation({
    mutationFn: (body: Dados) => exigir(api.POST('/api/convites', { body })),
    onSuccess: () => consultas.invalidateQueries({ queryKey: ['convites'] }),
  })

  if (data) return <LinkConvite criado={data} />

  return (
    <>
      <DialogHeader>
        <DialogTitle>Convidar pessoa</DialogTitle>
        <DialogDescription>O convite vale por 7 dias e só para este e-mail.</DialogDescription>
      </DialogHeader>
      <form noValidate onSubmit={handleSubmit((dados) => mutate(dados))}>
        <FieldGroup>
          <CampoTexto controle={control} nome="email" rotulo="E-mail" type="email" />
          <CamposPapel controle={control as unknown as Control<DadosPapel>} autor={autor} />
          <AvisoErro erro={error} />
          <Button type="submit" disabled={isPending}>
            Criar convite
          </Button>
        </FieldGroup>
      </form>
    </>
  )
}

function LinkConvite({ criado }: { criado: Esquemas['ConviteCriado'] }) {
  const link = `${window.location.origin}/convite#${criado.token}`
  const copiar = async () => {
    await navigator.clipboard.writeText(link)
    toast.success('Link copiado')
  }

  return (
    <>
      <DialogHeader>
        <DialogTitle>Convite criado</DialogTitle>
        <DialogDescription>
          {criado.emailEnviado
            ? `Enviamos o convite para ${criado.convite.email}. Você também pode compartilhar o link.`
            : `Envie este link para ${criado.convite.email}. Ele não aparece de novo.`}
        </DialogDescription>
      </DialogHeader>
      <Input readOnly value={link} aria-label="Link do convite" onFocus={(evento) => evento.target.select()} />
      <Button onClick={() => void copiar()}>Copiar link</Button>
    </>
  )
}
