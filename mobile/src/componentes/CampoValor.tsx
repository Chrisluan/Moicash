import { StyleSheet } from 'react-native'
import { Campo } from '@/componentes/Campo'
import { editarCentavos, formatarMoeda } from '@/lib/formatos'

type Propriedades = {
  rotulo: string
  valor: number
  moeda: string | undefined
  aoMudar: (valor: number) => void
  destaque?: boolean
  erro?: string
}

export function CampoValor({ rotulo, valor, moeda, aoMudar, destaque = false, erro }: Propriedades) {
  const texto = formatarMoeda(valor, moeda)
  return (
    <Campo
      rotulo={rotulo}
      inputMode="numeric"
      value={texto}
      onChangeText={(digitado) => aoMudar(editarCentavos(valor, texto, digitado))}
      erro={erro}
      style={destaque && estilos.destaque}
    />
  )
}

const estilos = StyleSheet.create({ destaque: { fontSize: 28, fontWeight: '600', minHeight: 60 } })
