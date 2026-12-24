import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { toast } from 'sonner'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoOpcoes } from '@/componentes/CampoOpcoes'
import { CampoTexto } from '@/componentes/CampoTexto'
import { AvisoErro } from '@/componentes/Estados'
import { api, type Esquemas, exigir } from '@/lib/api'

const esquema = z.object({ planoId: z.string(), venceEm: z.string() })

type Dados = z.infer<typeof esquema>
type Propriedades = { espaco: Esquemas['EspacoAdministrado']; planos: Esquemas['PlanoResumo'][]; aoSalvar: () => void }

export function FormularioAssinatura({ espaco, planos, aoSalvar }: Propriedades) {
  const consultas = useQueryClient()
  const { control, handleSubmit } = useForm<Dados>({
    resolver: zodResolver(esquema),
    defaultValues: { planoId: espaco.planoId ?? '', venceEm: espaco.venceEm ?? '' },
  })
  const { mutate, error, isPending } = useMutation({
    mutationFn: ({ planoId, venceEm }: Dados) =>
      exigir(
        api.PUT('/api/admin/espacos/{id}/assinatura', {
          params: { path: { id: espaco.id } },
          body: { planoId: planoId || null, venceEm: (planoId && venceEm) || null },
        }),
      ),
    onSuccess: async () => {
      toast.success('Assinatura atualizada')
      aoSalvar()
      await consultas.invalidateQueries({ queryKey: ['admin'] })
      await consultas.invalidateQueries({ queryKey: ['plano'] })
    },
  })

  return (
    <form noValidate onSubmit={handleSubmit((dados) => mutate(dados))}>
      <FieldGroup>
        <CampoOpcoes
          controle={control}
          nome="planoId"
          rotulo="Plano"
          opcoes={planos.map(({ id, nome }) => ({ valor: id, rotulo: nome }))}
          vazio="Sem assinatura"
        />
        <CampoTexto controle={control} nome="venceEm" rotulo="Vence em" type="date" ajuda="Em branco, a assinatura não vence" />
        <AvisoErro erro={error} />
        <Button type="submit" disabled={isPending}>
          Salvar
        </Button>
      </FieldGroup>
    </form>
  )
}
