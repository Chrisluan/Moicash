import { type ComponentProps, type SyntheticEvent, useId } from 'react'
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

type PropriedadesEntrada = Omit<ComponentProps<'input'>, 'value' | 'onChange'> & {
  valor: number
  aoMudar: (valor: number) => void
  moeda?: string
  aceitaNegativo?: boolean
}

export function EntradaValor({ valor, aoMudar, moeda, aceitaNegativo = false, ...entrada }: PropriedadesEntrada) {
  const levarAoFim = (evento: SyntheticEvent<HTMLInputElement>) => {
    const { selectionStart, selectionEnd, value } = evento.currentTarget
    if (selectionStart === selectionEnd && selectionEnd !== value.length) evento.currentTarget.setSelectionRange(value.length, value.length)
  }
  return (
    <Input
      {...entrada}
      inputMode={aceitaNegativo ? 'text' : 'numeric'}
      autoComplete="off"
      value={formatarMoeda(valor, moeda)}
      onSelect={levarAoFim}
      onChange={(evento) => aoMudar(lerCentavos(evento.target.value, aceitaNegativo))}
    />
  )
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
          <EntradaValor
            id={id}
            ref={field.ref}
            name={field.name}
            onBlur={field.onBlur}
            aria-invalid={fieldState.invalid}
            valor={field.value}
            aoMudar={field.onChange}
            moeda={moeda}
            aceitaNegativo={aceitaNegativo}
          />
          <FieldError errors={[fieldState.error]} />
        </Field>
      )}
    />
  )
}
