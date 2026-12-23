import { useId } from 'react'
import { type Control, Controller, type FieldPath, type FieldValues } from 'react-hook-form'
import { Field, FieldLabel } from '@/components/ui/field'
import { Switch } from '@/components/ui/switch'

type Propriedades<T extends FieldValues> = { controle: Control<T>; nome: FieldPath<T>; rotulo: string }

export function CampoLigado<T extends FieldValues>({ controle, nome, rotulo }: Propriedades<T>) {
  const id = useId()
  return (
    <Controller
      control={controle}
      name={nome}
      render={({ field }) => (
        <Field orientation="horizontal">
          <Switch id={id} checked={field.value} onCheckedChange={field.onChange} />
          <FieldLabel htmlFor={id}>{rotulo}</FieldLabel>
        </Field>
      )}
    />
  )
}
