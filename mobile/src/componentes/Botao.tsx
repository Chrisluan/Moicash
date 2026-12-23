import { ActivityIndicator, Pressable, StyleSheet } from 'react-native'
import { Texto } from '@/componentes/Texto'
import { useTema } from '@/lib/tema'

type Propriedades = {
  titulo: string
  aoTocar: () => void
  variante?: 'primario' | 'contorno' | 'perigo'
  ocupado?: boolean
  desativado?: boolean
  rotulo?: string
}

export function Botao({ titulo, aoTocar, variante = 'primario', ocupado = false, desativado = false, rotulo }: Propriedades) {
  const { cores } = useTema()
  const primario = variante === 'primario'
  const cor = primario ? 'sobrePrimaria' : variante === 'perigo' ? 'erro' : 'texto'
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel={rotulo ?? titulo}
      accessibilityState={{ disabled: desativado || ocupado, busy: ocupado }}
      disabled={desativado || ocupado}
      onPress={aoTocar}
      style={({ pressed }) => [
        estilos.botao,
        {
          backgroundColor: primario ? cores.primaria : 'transparent',
          borderColor: primario ? cores.primaria : cores.borda,
          opacity: pressed || desativado || ocupado ? 0.6 : 1,
        },
      ]}
    >
      {ocupado && <ActivityIndicator size="small" color={cores[cor]} />}
      <Texto cor={cor} forte>
        {titulo}
      </Texto>
    </Pressable>
  )
}

const estilos = StyleSheet.create({
  botao: {
    minHeight: 48,
    paddingHorizontal: 16,
    borderWidth: 1,
    borderRadius: 10,
    flexDirection: 'row',
    gap: 8,
    alignItems: 'center',
    justifyContent: 'center',
  },
})
