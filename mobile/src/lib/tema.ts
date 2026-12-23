import { useColorScheme } from 'react-native'

const claro = {
  fundo: '#ffffff',
  texto: '#0a0a0a',
  cartao: '#ffffff',
  primaria: '#171717',
  sobrePrimaria: '#fafafa',
  suave: '#f5f5f5',
  textoSuave: '#666666',
  borda: '#e5e5e5',
  erro: '#c10007',
  receita: '#08791a',
  alerta: '#8a5a00',
}

const escuro: typeof claro = {
  fundo: '#0a0a0a',
  texto: '#fafafa',
  cartao: '#171717',
  primaria: '#e5e5e5',
  sobrePrimaria: '#171717',
  suave: '#262626',
  textoSuave: '#a1a1a1',
  borda: '#333333',
  erro: '#ff6467',
  receita: '#2ec446',
  alerta: '#fbb315',
}

export type Cores = typeof claro

export function useTema() {
  const noEscuro = useColorScheme() === 'dark'
  return { cores: noEscuro ? escuro : claro, noEscuro }
}
