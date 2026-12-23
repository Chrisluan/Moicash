import { Modal, StyleSheet, View } from 'react-native'
import { Botao } from '@/componentes/Botao'
import { Texto } from '@/componentes/Texto'
import { useTema } from '@/lib/tema'

type Propriedades = {
  aberta: boolean
  titulo: string
  descricao: string
  confirmar: string
  aoConfirmar: () => void
  aoCancelar: () => void
}

export function Confirmacao({ aberta, titulo, descricao, confirmar, aoConfirmar, aoCancelar }: Propriedades) {
  const { cores } = useTema()
  return (
    <Modal visible={aberta} transparent animationType="fade" onRequestClose={aoCancelar}>
      <View style={estilos.fundo}>
        <View accessibilityRole="alert" style={[estilos.caixa, { backgroundColor: cores.cartao, borderColor: cores.borda }]}>
          <Texto tamanho="titulo" forte>
            {titulo}
          </Texto>
          <Texto cor="textoSuave">{descricao}</Texto>
          <Botao titulo={confirmar} variante="perigo" aoTocar={aoConfirmar} />
          <Botao titulo="Cancelar" variante="contorno" aoTocar={aoCancelar} />
        </View>
      </View>
    </Modal>
  )
}

const estilos = StyleSheet.create({
  fundo: { flex: 1, justifyContent: 'center', padding: 24, backgroundColor: '#00000099' },
  caixa: { borderWidth: 1, borderRadius: 14, padding: 20, gap: 12 },
})
