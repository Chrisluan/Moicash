import { useMutation } from '@tanstack/react-query'
import { SearchIcon } from 'lucide-react'
import { type Control, useWatch } from 'react-hook-form'
import { Button } from '@/components/ui/button'
import { AvisoErro } from '@/componentes/Estados'
import type { Formulario } from '@/features/cadastros/definicoes'
import { api, exigir } from '@/lib/api'

type Achados = Partial<Pick<Formulario, 'nome' | 'email' | 'telefone' | 'endereco'>>

const CNPJ = /^[\dA-Z]{12}\d{2}$/
const CEP = /^\d{5}-?\d{3}$/

export function BuscarDados({ controle, aoAchar }: { controle: Control<Formulario>; aoAchar: (achados: Achados) => void }) {
  const [documento, endereco] = useWatch({ control: controle, name: ['documento', 'endereco'] })
  const cnpj = documento.toUpperCase().replace(/[^\dA-Z]/g, '')
  const cep = endereco.trim()
  const { mutate, error, isPending } = useMutation({
    mutationFn: async (por: 'cnpj' | 'cep'): Promise<Achados> => {
      if (por === 'cep') {
        return exigir(api.GET('/api/consultas/cep/{cep}', { params: { path: { cep } } }))
      }
      const empresa = await exigir(api.GET('/api/consultas/cnpj/{cnpj}', { params: { path: { cnpj } } }))
      return Object.fromEntries(Object.entries(empresa).filter(([, valor]) => valor))
    },
    onSuccess: aoAchar,
  })

  return (
    <>
      {CNPJ.test(cnpj) && (
        <Button type="button" variant="outline" disabled={isPending} onClick={() => mutate('cnpj')}>
          <SearchIcon />
          Buscar dados do CNPJ
        </Button>
      )}
      {CEP.test(cep) && (
        <Button type="button" variant="outline" disabled={isPending} onClick={() => mutate('cep')}>
          <SearchIcon />
          Buscar endereço do CEP
        </Button>
      )}
      <AvisoErro erro={error} />
    </>
  )
}
