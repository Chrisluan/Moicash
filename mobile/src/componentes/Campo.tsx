import type { ReactNode } from 'react'
import { StyleSheet, TextInput, type TextInputProps, View } from 'react-native'
import { Texto } from '@/componentes/Texto'
import { useTema } from '@/lib/tema'

type Moldura = { rotulo: string; erro?: string; ajuda?: string; children: ReactNode }

export function Moldura({ rotulo, erro, ajuda, children }: Moldura) {
  return (
    <View style={estilos.grupo}>
      <Texto tamanho="pequeno" forte>
        {rotulo}
      </Texto>
      {children}
      {ajuda && (
        <Texto tamanho="pequeno" cor="textoSuave">
          {ajuda}
        </Texto>
      )}
      {erro && (
        <Texto tamanho="pequeno" cor="erro" accessibilityRole="alert">
          {erro}
        </Texto>
      )}
    </View>
  )
}

export function Campo({ rotulo, erro, ajuda, style, ...entrada }: TextInputProps & Omit<Moldura, 'children'>) {
  const { cores } = useTema()
  return (
    <Moldura rotulo={rotulo} erro={erro} ajuda={ajuda}>
      <TextInput
        accessibilityLabel={rotulo}
        placeholderTextColor={cores.textoSuave}
        {...entrada}
        style={[
          estilos.entrada,
          { color: cores.texto, borderColor: erro ? cores.erro : cores.borda, backgroundColor: cores.cartao },
          entrada.editable === false && { opacity: 0.6 },
          style,
        ]}
      />
    </Moldura>
  )
}

const estilos = StyleSheet.create({
  grupo: { gap: 6 },
  entrada: { minHeight: 48, borderWidth: 1, borderRadius: 10, paddingHorizontal: 12, paddingVertical: 10, fontSize: 16 },
})
