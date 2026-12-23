import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'

export type Opcao = { valor: string; rotulo: string }

const NENHUM = 'nenhum-selecionado'

type Propriedades = {
  id?: string
  rotulo?: string
  valor: string
  aoMudar: (valor: string) => void
  opcoes: Opcao[]
  vazio?: string
}

export function Seletor({ id, rotulo, valor, aoMudar, opcoes, vazio }: Propriedades) {
  return (
    <Select
      value={valor || (vazio ? NENHUM : '')}
      onValueChange={(novo) => aoMudar(novo === NENHUM ? '' : novo)}
    >
      <SelectTrigger id={id} aria-label={rotulo} className="w-full min-w-0">
        <SelectValue placeholder="Selecione" />
      </SelectTrigger>
      <SelectContent>
        {vazio && <SelectItem value={NENHUM}>{vazio}</SelectItem>}
        {opcoes.map(({ valor: opcao, rotulo: texto }) => (
          <SelectItem key={opcao} value={opcao}>
            {texto}
          </SelectItem>
        ))}
      </SelectContent>
    </Select>
  )
}
