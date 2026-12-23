import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { QRCodeSVG } from 'qrcode.react'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoTexto } from '@/componentes/CampoTexto'
import { AvisoErro } from '@/componentes/Estados'
import { api, type Esquemas, exigir } from '@/lib/api'

const esquemaSenha = z.object({ senha: z.string().min(1, 'Informe a senha') })
const esquemaCodigo = z.object({ codigo: z.string().trim().min(6, 'Informe o código') })
const esquemaDesativar = esquemaSenha.extend(esquemaCodigo.shape)

export function VerificacaoDuasEtapas({ ativa }: { ativa: boolean }) {
  const consultas = useQueryClient()
  const [iniciado, setIniciado] = useState<Esquemas['MfaIniciado']>()
  const [codigos, setCodigos] = useState<string[]>()
  const atualizar = () => consultas.invalidateQueries({ queryKey: ['eu'] })

  if (codigos) return <CodigosRecuperacao codigos={codigos} aoConcluir={() => setCodigos(undefined)} />
  if (ativa) return <Desativar aoDesativar={atualizar} />
  if (!iniciado) return <Iniciar aoIniciar={setIniciado} />

  const concluir = (novos: string[]) => {
    setCodigos(novos)
    setIniciado(undefined)
    void atualizar()
  }
  return <Ativar iniciado={iniciado} aoAtivar={concluir} />
}

function Iniciar({ aoIniciar }: { aoIniciar: (iniciado: Esquemas['MfaIniciado']) => void }) {
  const { control, handleSubmit } = useForm({ resolver: zodResolver(esquemaSenha), defaultValues: { senha: '' } })
  const { mutate, error, isPending } = useMutation({
    mutationFn: (body: z.infer<typeof esquemaSenha>) => exigir(api.POST('/api/eu/mfa/iniciar', { body })),
    onSuccess: aoIniciar,
  })

  return (
    <form noValidate onSubmit={handleSubmit((dados) => mutate(dados))}>
      <FieldGroup>
        <p className="text-sm text-muted-foreground">Proteja a conta com um código gerado no celular a cada entrada.</p>
        <CampoTexto controle={control} nome="senha" rotulo="Confirme sua senha" type="password" autoComplete="current-password" />
        <AvisoErro erro={error} />
        <Button type="submit" className="self-start" disabled={isPending}>
          Configurar
        </Button>
      </FieldGroup>
    </form>
  )
}

type PropriedadesAtivar = { iniciado: Esquemas['MfaIniciado']; aoAtivar: (codigos: string[]) => void }

function Ativar({ iniciado, aoAtivar }: PropriedadesAtivar) {
  const { control, handleSubmit } = useForm({ resolver: zodResolver(esquemaCodigo), defaultValues: { codigo: '' } })
  const { mutate, error, isPending } = useMutation({
    mutationFn: (body: z.infer<typeof esquemaCodigo>) => exigir(api.POST('/api/eu/mfa/ativar', { body })),
    onSuccess: ({ codigosRecuperacao }) => aoAtivar(codigosRecuperacao),
  })

  return (
    <form noValidate onSubmit={handleSubmit((dados) => mutate(dados))}>
      <FieldGroup>
        <p className="text-sm text-muted-foreground">Leia o código no aplicativo autenticador e digite os 6 números.</p>
        <div className="self-start rounded-lg bg-white p-3">
          <QRCodeSVG value={iniciado.uri} title="Código QR para o autenticador" size={176} />
        </div>
        <p className="text-sm">
          Ou digite a chave: <code className="break-all">{iniciado.segredo}</code>
        </p>
        <CampoTexto controle={control} nome="codigo" rotulo="Código" inputMode="numeric" autoComplete="one-time-code" />
        <AvisoErro erro={error} />
        <Button type="submit" className="self-start" disabled={isPending}>
          Ativar
        </Button>
      </FieldGroup>
    </form>
  )
}

function CodigosRecuperacao({ codigos, aoConcluir }: { codigos: string[]; aoConcluir: () => void }) {
  return (
    <div className="flex flex-col gap-4">
      <p className="text-sm">
        Verificação ativada. Guarde estes códigos em local seguro: cada um vale uma vez e eles não aparecem de novo.
      </p>
      <ul className="grid gap-1 rounded-md bg-muted p-3 font-mono text-sm sm:grid-cols-2">
        {codigos.map((codigo) => (
          <li key={codigo}>{codigo}</li>
        ))}
      </ul>
      <Button className="self-start" onClick={aoConcluir}>
        Já guardei
      </Button>
    </div>
  )
}

function Desativar({ aoDesativar }: { aoDesativar: () => void }) {
  const { control, handleSubmit } = useForm({
    resolver: zodResolver(esquemaDesativar),
    defaultValues: { senha: '', codigo: '' },
  })
  const { mutate, error, isPending } = useMutation({
    mutationFn: (body: z.infer<typeof esquemaDesativar>) => exigir(api.POST('/api/eu/mfa/desativar', { body })),
    onSuccess: aoDesativar,
  })

  return (
    <form noValidate onSubmit={handleSubmit((dados) => mutate(dados))}>
      <FieldGroup>
        <p className="text-sm text-muted-foreground">Ativa. Para desativar, confirme sua senha e um código.</p>
        <CampoTexto controle={control} nome="senha" rotulo="Senha" type="password" autoComplete="current-password" />
        <CampoTexto controle={control} nome="codigo" rotulo="Código" autoComplete="one-time-code" />
        <AvisoErro erro={error} />
        <Button type="submit" variant="destructive" className="self-start" disabled={isPending}>
          Desativar
        </Button>
      </FieldGroup>
    </form>
  )
}
