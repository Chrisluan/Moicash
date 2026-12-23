import { zodResolver } from '@hookform/resolvers/zod'
import { useForm, useWatch } from 'react-hook-form'
import { toast } from 'sonner'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoLigado } from '@/componentes/CampoLigado'
import { CampoOpcoes } from '@/componentes/CampoOpcoes'
import { AvisoErro, Carregando, Falha } from '@/componentes/Estados'
import { type Preferencias, usePreferencias, useSalvarPreferencias } from '@/features/avisos/usePreferencias'

const esquema = z.object({
  avisarVencimentos: z.boolean(),
  avisarPorEmail: z.boolean(),
  antecedenciaDias: z.string(),
  hora: z.string(),
})

const horas = Array.from({ length: 24 }, (_, hora) => ({ valor: String(hora), rotulo: `${String(hora).padStart(2, '0')}:00` }))
const antecedencias = Array.from({ length: 16 }, (_, dias) => ({
  valor: String(dias),
  rotulo: dias === 0 ? 'No dia' : dias === 1 ? '1 dia antes' : `${dias} dias antes`,
}))

export function Lembretes() {
  const { data, error, refetch } = usePreferencias()
  if (error) return <Falha erro={error} aoTentar={() => void refetch()} />
  if (!data) return <Carregando />
  return <Formulario key={data.rev} preferencias={data} />
}

function Formulario({ preferencias }: { preferencias: Preferencias }) {
  const { control, handleSubmit } = useForm({
    resolver: zodResolver(esquema),
    defaultValues: {
      ...preferencias,
      antecedenciaDias: String(preferencias.antecedenciaDias),
      hora: String(preferencias.hora),
    },
  })
  const ligado = useWatch({ control, name: 'avisarVencimentos' })
  const { mutate, error, isPending } = useSalvarPreferencias(preferencias, () => toast.success('Lembretes salvos'))
  const salvar = ({ antecedenciaDias, hora, ...avisos }: z.infer<typeof esquema>) =>
    mutate({ ...avisos, antecedenciaDias: Number(antecedenciaDias), hora: Number(hora) })

  return (
    <form noValidate onSubmit={handleSubmit(salvar)}>
      <FieldGroup>
        <CampoLigado controle={control} nome="avisarVencimentos" rotulo="Avisar sobre vencimentos neste espaço" />
        {ligado && (
          <>
            <div className="grid gap-4 sm:grid-cols-2">
              <CampoOpcoes controle={control} nome="antecedenciaDias" rotulo="Antecedência" opcoes={antecedencias} />
              <CampoOpcoes controle={control} nome="hora" rotulo="Horário" opcoes={horas} />
            </div>
            <CampoLigado controle={control} nome="avisarPorEmail" rotulo="Enviar também por e-mail" />
          </>
        )}
        <AvisoErro erro={error} />
        <Button type="submit" className="self-start" disabled={isPending}>
          Salvar lembretes
        </Button>
      </FieldGroup>
    </form>
  )
}
