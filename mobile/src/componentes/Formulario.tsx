import type { ReactNode } from 'react'
import { KeyboardAvoidingView, Platform, ScrollView, StyleSheet } from 'react-native'
import { SafeAreaView } from 'react-native-safe-area-context'

export function Formulario({ children }: { children: ReactNode }) {
  return (
    <SafeAreaView edges={['bottom', 'left', 'right']} style={estilos.tela}>
      <KeyboardAvoidingView style={estilos.tela} behavior={Platform.OS === 'ios' ? 'padding' : undefined}>
        <ScrollView keyboardShouldPersistTaps="handled" contentContainerStyle={estilos.conteudo}>
          {children}
        </ScrollView>
      </KeyboardAvoidingView>
    </SafeAreaView>
  )
}

const estilos = StyleSheet.create({
  tela: { flex: 1 },
  conteudo: { padding: 16, gap: 16, width: '100%', maxWidth: 560, alignSelf: 'center' },
})
