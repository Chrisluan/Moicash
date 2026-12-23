import type { ComponentProps } from 'react'
import { useId } from 'react'
import { type Control, Controller, type FieldPath, type FieldValues } from 'react-hook-form'
import { Field, FieldDescription, FieldError, FieldLabel } from '@/components/ui/field'
import { Input } from '@/components/ui/input'

type Propriedades<T extends FieldValues> = Pick<ComponentProps<'input'>, 'type' | 'autoComplete' | 'inputMode' | 'autoFocus'> & {
  controle: Control<T>
  nome: FieldPath<T>
  rotulo: string
  ajuda?: string
}

export function CampoTexto<T extends FieldValues>({ controle, nome, rotulo, ajuda, ...entrada }: Propriedades<T>) {
  const id = useId()
  return (
    <Controller
      control={controle}
      name={nome}
      render={({ field, fieldState }) => (
        <Field data-invalid={fieldState.invalid}>
          <FieldLabel htmlFor={id}>{rotulo}</FieldLabel>
          <Input id={id} aria-invalid={fieldState.invalid} {...entrada} {...field} />
          {ajuda && <FieldDescription>{ajuda}</FieldDescription>}
          <FieldError errors={[fieldState.error]} />
        </Field>
      )}
    />
  )
}
