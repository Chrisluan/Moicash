import { Text, type TextProps } from 'react-native'
import { type Cores, useTema } from '@/lib/tema'

const tamanhos = { pequeno: 13, normal: 16, titulo: 20 }

type Propriedades = TextProps & { tamanho?: keyof typeof tamanhos; cor?: keyof Cores; forte?: boolean }

export function Texto({ tamanho = 'normal', cor = 'texto', forte = false, style, ...resto }: Propriedades) {
  const { cores } = useTema()
  return <Text {...resto} style={[{ color: cores[cor], fontSize: tamanhos[tamanho], fontWeight: forte ? '600' : '400' }, style]} />
}
