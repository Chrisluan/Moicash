import { useMutation } from '@tanstack/react-query'
import { useId, useState } from 'react'
import { Button } from '@/components/ui/button'
import { Field, FieldGroup, FieldLabel } from '@/components/ui/field'
import { Input } from '@/components/ui/input'
import { AvisoErro } from '@/componentes/Estados'
import { useInvalidarFinancas } from '@/features/cadastros/recursos'
import { classes, rotulosClasse } from '@/features/investimentos/classes'
import { api, type Esquemas, exigir } from '@/lib/api'
import { formatarPercentual } from '@/lib/formatos'

const paraCentesimos = (texto = '') => Math.round(Number(texto.replace(',', '.')) * 100)

export function FormularioAlvos({ alocacao, aoSalvar }: { alocacao: Esquemas['FatiaCarteira'][]; aoSalvar: () => void }) {
  const id = useId()
  const invalidar = useInvalidarFinancas()
  const [valores, setValores] = useState<Record<string, string>>(() =>
    Object.fromEntries(alocacao.filter(({ alvo }) => alvo > 0).map(({ classe, alvo }) => [classe, String(alvo / 100).replace('.', ',')])),
  )
  const total = Object.values(valores).reduce((soma, valor) => soma + paraCentesimos(valor), 0)
  const { mutate, error, isPending } = useMutation({
    mutationFn: () =>
      exigir(
        api.PUT('/api/investimentos/alvos', {
          body: {
            alvos: classes.map((classe) => ({ classe, percentual: paraCentesimos(valores[classe]) })).filter(({ percentual }) => percentual > 0),
          },
        }),
      ),
    onSuccess: async () => {
      aoSalvar()
      await invalidar()
    },
  })

  return (
    <form
      onSubmit={(evento) => {
        evento.preventDefault()
        mutate()
      }}
    >
      <FieldGroup>
        <div className="grid grid-cols-2 gap-4">
          {classes.map((classe) => (
            <Field key={classe}>
              <FieldLabel htmlFor={`${id}-${classe}`}>{rotulosClasse[classe]} (%)</FieldLabel>
              <Input
                id={`${id}-${classe}`}
                inputMode="decimal"
                autoComplete="off"
                pattern="\d{1,3}([.,]\d{1,2})?"
                title="Informe um percentual, como 25 ou 12,5"
                value={valores[classe] ?? ''}
                onChange={({ target }) => setValores((atuais) => ({ ...atuais, [classe]: target.value }))}
              />
            </Field>
          ))}
        </div>
        <p aria-live="polite" className="text-sm text-muted-foreground">
          Total: {Number.isNaN(total) ? '—' : formatarPercentual(total)}. Deixe tudo em branco para não usar.
        </p>
        <AvisoErro erro={error} />
        <Button type="submit" disabled={isPending || (total !== 0 && total !== 10000)}>
          Salvar
        </Button>
      </FieldGroup>
    </form>
  )
}
