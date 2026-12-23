import { useId } from 'react'
import { type Control, Controller, type FieldPath, type FieldValues } from 'react-hook-form'
import { Field, FieldError, FieldLabel } from '@/components/ui/field'
import { Seletor } from '@/componentes/Seletor'
import type { Opcao } from '@/componentes/Seletor'

type Propriedades<T extends FieldValues> = {
  controle: Control<T>
  nome: FieldPath<T>
  rotulo: string
  opcoes: Opcao[]
  vazio?: string
  aoMudar?: () => void
}

export function CampoOpcoes<T extends FieldValues>({ controle, nome, rotulo, opcoes, vazio, aoMudar }: Propriedades<T>) {
  const id = useId()
  return (
    <Controller
      control={controle}
      name={nome}
      render={({ field, fieldState }) => (
        <Field data-invalid={fieldState.invalid}>
          <FieldLabel htmlFor={id}>{rotulo}</FieldLabel>
          <Seletor
            id={id}
            valor={field.value}
            aoMudar={(valor) => {
              field.onChange(valor)
              aoMudar?.()
            }}
            opcoes={opcoes}
            vazio={vazio}
          />
          <FieldError errors={[fieldState.error]} />
        </Field>
      )}
    />
  )
}
