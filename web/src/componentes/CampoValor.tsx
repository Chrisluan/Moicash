import { useId } from 'react'
import { type Control, Controller, type FieldPath, type FieldValues } from 'react-hook-form'
import { Field, FieldError, FieldLabel } from '@/components/ui/field'
import { Input } from '@/components/ui/input'
import { formatarMoeda } from '@/lib/formatos'

const MAXIMO_DIGITOS = 13

type Propriedades<T extends FieldValues> = {
  controle: Control<T>
  nome: FieldPath<T>
  rotulo: string
  moeda?: string
  aceitaNegativo?: boolean
}

function lerCentavos(texto: string, aceitaNegativo: boolean) {
  const centavos = Number(texto.replace(/\D/g, '').slice(0, MAXIMO_DIGITOS))
  const negativo = aceitaNegativo && (texto.match(/-/g)?.length ?? 0) % 2 === 1
  return negativo ? -centavos : centavos
}

export function CampoValor<T extends FieldValues>({ controle, nome, rotulo, moeda, aceitaNegativo = false }: Propriedades<T>) {
  const id = useId()
  return (
    <Controller
      control={controle}
      name={nome}
      render={({ field, fieldState }) => (
        <Field data-invalid={fieldState.invalid}>
          <FieldLabel htmlFor={id}>{rotulo}</FieldLabel>
          <Input
            {...field}
            id={id}
            inputMode={aceitaNegativo ? 'text' : 'numeric'}
            autoComplete="off"
            aria-invalid={fieldState.invalid}
            value={formatarMoeda(field.value, moeda)}
            onChange={(evento) => field.onChange(lerCentavos(evento.target.value, aceitaNegativo))}
          />
          <FieldError errors={[fieldState.error]} />
        </Field>
      )}
    />
  )
}
