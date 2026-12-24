import { Pressable, StyleSheet } from 'react-native'
import { Texto } from '@/componentes/Texto'
import { useTema } from '@/lib/tema'

type Propriedades = { texto: string; aoTocar: () => void; erro?: boolean }

export function Faixa({ texto, aoTocar, erro = false }: Propriedades) {
  const { cores } = useTema()
  return (
    <Pressable accessibilityRole="button" onPress={aoTocar} style={[estilos.faixa, { backgroundColor: cores.suave }]}>
      <Texto tamanho="pequeno" forte cor={erro ? 'erro' : 'texto'} accessibilityLiveRegion="polite">
        {texto}
      </Texto>
    </Pressable>
  )
}

const estilos = StyleSheet.create({ faixa: { borderRadius: 10, padding: 12 } })
