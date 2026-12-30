import { corDoValor, formatarComSinal, formatarMoeda } from '@/lib/formatos'

type Propriedades = {
  centavos: number
  moeda?: string
  comSinal?: boolean
  /** Para valores a pagar ou devidos, que aparecem sem o sinal de menos. */
  saida?: boolean
}

export function Dinheiro({ centavos, moeda, comSinal = false, saida = false }: Propriedades) {
  const formatar = comSinal ? formatarComSinal : formatarMoeda
  return <span className={corDoValor(saida ? -centavos : centavos)}>{formatar(centavos, moeda)}</span>
}
