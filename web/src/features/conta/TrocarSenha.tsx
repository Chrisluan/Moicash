import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { toast } from 'sonner'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoTexto } from '@/componentes/CampoTexto'
import { AvisoErro } from '@/componentes/Estados'
import { senhaNova } from '@/features/autenticacao/esquemas'
import { api, exigir } from '@/lib/api'

const esquema = z.object({ senhaAtual: z.string().min(1, 'Informe a senha atual'), novaSenha: senhaNova })

type Dados = z.infer<typeof esquema>

export function TrocarSenha() {
  const consultas = useQueryClient()
  const { control, handleSubmit, reset } = useForm<Dados>({
    resolver: zodResolver(esquema),
    defaultValues: { senhaAtual: '', novaSenha: '' },
  })
  const { mutate, error, isPending } = useMutation({
    mutationFn: (body: Dados) => exigir(api.PUT('/api/eu/senha', { body })),
    onSuccess: async () => {
      reset()
      toast.success('Senha alterada. As outras sessões foram encerradas')
      await consultas.invalidateQueries({ queryKey: ['sessoes'] })
    },
  })

  return (
    <form noValidate onSubmit={handleSubmit((dados) => mutate(dados))}>
      <FieldGroup>
        <CampoTexto controle={control} nome="senhaAtual" rotulo="Senha atual" type="password" autoComplete="current-password" />
        <CampoTexto
          controle={control}
          nome="novaSenha"
          rotulo="Nova senha"
          ajuda="Pelo menos 10 caracteres"
          type="password"
          autoComplete="new-password"
        />
        <AvisoErro erro={error} />
        <Button type="submit" className="self-start" disabled={isPending}>
          Alterar senha
        </Button>
      </FieldGroup>
    </form>
  )
}
