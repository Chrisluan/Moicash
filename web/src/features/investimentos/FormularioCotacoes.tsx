import { useMutation } from '@tanstack/react-query'
import { useId, useState } from 'react'
import { Button } from '@/components/ui/button'
import { Field, FieldGroup, FieldLabel } from '@/components/ui/field'
import { Input } from '@/components/ui/input'
import { AvisoErro } from '@/componentes/Estados'
import { useInvalidarFinancas } from '@/features/cadastros/recursos'
import { paraApi, paraTela } from '@/features/investimentos/classes'
import { api, type Esquemas, exigir } from '@/lib/api'
import { hojeIso } from '@/lib/formatos'

export function FormularioCotacoes({ itens, aoSalvar }: { itens: Esquemas['ItemCarteira'][]; aoSalvar: () => void }) {
  const id = useId()
  const invalidar = useInvalidarFinancas()
  const [data, setData] = useState(hojeIso())
  const [valores, setValores] = useState<Record<string, string>>({})
  const { mutate, error, isPending } = useMutation({
    mutationFn: () =>
      exigir(
        api.PUT('/api/investimentos/cotacoes', {
          body: {
            cotacoes: Object.entries(valores)
              .filter(([, valor]) => valor.trim() !== '')
              .map(([ativoId, valor]) => ({ ativoId, data, valor: paraApi(valor) })),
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
        <Field>
          <FieldLabel htmlFor={`${id}-data`}>Data</FieldLabel>
          <Input id={`${id}-data`} type="date" required value={data} onChange={({ target }) => setData(target.value)} />
        </Field>
        {itens.map(({ ativoId, codigo, nome, moeda, cotacao }) => (
          <Field key={ativoId}>
            <FieldLabel htmlFor={`${id}-${ativoId}`}>
              {codigo ?? nome} ({moeda})
            </FieldLabel>
            <Input
              id={`${id}-${ativoId}`}
              inputMode="decimal"
              autoComplete="off"
              pattern="\d{1,12}([.,]\d{1,10})?"
              title="Informe só o número, como 38,45"
              placeholder={cotacao ? paraTela(cotacao) : undefined}
              value={valores[ativoId] ?? ''}
              onChange={({ target }) => setValores((atuais) => ({ ...atuais, [ativoId]: target.value }))}
            />
          </Field>
        ))}
        <AvisoErro erro={error} />
        <Button type="submit" disabled={isPending || !Object.values(valores).some((valor) => valor.trim() !== '')}>
          Salvar
        </Button>
      </FieldGroup>
    </form>
  )
}
