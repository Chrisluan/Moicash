import { type ComponentRef, type ReactNode, useRef, useState } from 'react'
import { KeyboardAvoidingView, ScrollView, StyleSheet, View } from 'react-native'
import { SafeAreaView } from 'react-native-safe-area-context'

export function Formulario({ children }: { children: ReactNode }) {
  const area = useRef<ComponentRef<typeof View>>(null)
  const [topo, setTopo] = useState(0)

  return (
    <SafeAreaView edges={['bottom', 'left', 'right']} style={estilos.tela}>
      <View ref={area} style={estilos.tela} onLayout={() => area.current?.measureInWindow((_x, y) => setTopo(y))}>
        <KeyboardAvoidingView style={estilos.tela} behavior="padding" keyboardVerticalOffset={topo}>
          <ScrollView keyboardShouldPersistTaps="handled" contentContainerStyle={estilos.conteudo}>
            {children}
          </ScrollView>
        </KeyboardAvoidingView>
      </View>
    </SafeAreaView>
  )
}

const estilos = StyleSheet.create({
  tela: { flex: 1 },
  conteudo: { padding: 16, gap: 16, width: '100%', maxWidth: 560, alignSelf: 'center' },
})
