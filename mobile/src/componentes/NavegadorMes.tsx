import { Pressable, StyleSheet, View } from 'react-native'
import { Texto } from '@/componentes/Texto'
import { deslocarMes, formatarMes } from '@/lib/formatos'

export function NavegadorMes({ mes, aoMudar }: { mes: string; aoMudar: (mes: string) => void }) {
  return (
    <View style={estilos.linha}>
      <Passo rotulo="Mês anterior" sinal="‹" aoTocar={() => aoMudar(deslocarMes(mes, -1))} />
      <Texto forte style={estilos.mes} accessibilityLiveRegion="polite">
        {formatarMes(mes)}
      </Texto>
      <Passo rotulo="Próximo mês" sinal="›" aoTocar={() => aoMudar(deslocarMes(mes, 1))} />
    </View>
  )
}

function Passo({ rotulo, sinal, aoTocar }: { rotulo: string; sinal: string; aoTocar: () => void }) {
  return (
    <Pressable accessibilityRole="button" accessibilityLabel={rotulo} onPress={aoTocar} style={estilos.passo}>
      <Texto tamanho="titulo">{sinal}</Texto>
    </Pressable>
  )
}

const estilos = StyleSheet.create({
  linha: { flexDirection: 'row', alignItems: 'center', gap: 8 },
  mes: { flex: 1, textAlign: 'center' },
  passo: { width: 48, height: 48, alignItems: 'center', justifyContent: 'center' },
})
