import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { DarkTheme, DefaultTheme, Stack, ThemeProvider } from 'expo-router'
import { StatusBar } from 'expo-status-bar'
import { useState } from 'react'
import { ActivityIndicator, StyleSheet, View } from 'react-native'
import { SafeAreaProvider, SafeAreaView } from 'react-native-safe-area-context'
import { Botao } from '@/componentes/Botao'
import { Formulario } from '@/componentes/Formulario'
import { Texto } from '@/componentes/Texto'
import { Painel } from '@/features/painel/Painel'
import { PerguntaTransferencia } from '@/features/transferencias/PerguntaTransferencia'
import { useTema } from '@/lib/tema'
import { ProvedorSessao, useSessao } from '@/sessao/Sessao'

const consultas = new QueryClient({
  defaultOptions: {
    queries: { networkMode: 'always', staleTime: Infinity, retry: false },
    mutations: { networkMode: 'always', retry: false },
  },
})

export default function Raiz() {
  return (
    <SafeAreaProvider>
      <QueryClientProvider client={consultas}>
        <ProvedorSessao>
          <Conteudo />
        </ProvedorSessao>
      </QueryClientProvider>
    </SafeAreaProvider>
  )
}

function Conteudo() {
  const { cores, noEscuro } = useTema()
  const { carregando, falha, aberta, sair } = useSessao()
  const [semPainel, setSemPainel] = useState(false)
  const base = noEscuro ? DarkTheme : DefaultTheme
  const tema = {
    ...base,
    colors: { ...base.colors, background: cores.fundo, card: cores.fundo, text: cores.texto, border: cores.borda, primary: cores.texto },
  }
  const fundo = [estilos.tela, { backgroundColor: cores.fundo }]

  return (
    <ThemeProvider value={tema}>
      <StatusBar style={noEscuro ? 'light' : 'dark'} />
      {aberta ? (
        <View key={aberta.salva.tenantId} style={estilos.tela}>
          <Stack screenOptions={{ headerBackButtonDisplayMode: 'minimal' }}>
            <Stack.Screen name="index" options={{ headerShown: false }} />
            <Stack.Screen name="lancamento" options={{ title: 'Lançamento' }} />
            <Stack.Screen name="saldos" options={{ title: 'Saldos' }} />
            <Stack.Screen name="extrato" options={{ title: 'Extrato' }} />
            <Stack.Screen name="pendencias" options={{ title: 'Para enviar' }} />
            <Stack.Screen name="conta" options={{ title: 'Conta' }} />
            <Stack.Screen name="reentrar" options={{ title: 'Entrar novamente' }} />
          </Stack>
          <PerguntaTransferencia />
        </View>
      ) : carregando ? (
        <View style={[fundo, estilos.centro]}>
          <ActivityIndicator accessibilityLabel="Abrindo" color={cores.texto} />
        </View>
      ) : falha ? (
        <SafeAreaView edges={['top']} style={fundo}>
          <Formulario>
            <Texto tamanho="titulo" forte accessibilityRole="header">
              Moicash
            </Texto>
            <Texto cor="erro">Não foi possível abrir os dados guardados neste aparelho. Feche o aplicativo e abra de novo.</Texto>
            <Texto cor="textoSuave">Se continuar, entre novamente. O que já foi enviado ao servidor volta na sincronização.</Texto>
            <Botao titulo="Entrar novamente" variante="contorno" aoTocar={() => void sair()} />
          </Formulario>
        </SafeAreaView>
      ) : (
        <SafeAreaView style={fundo}>
          {semPainel ? (
            <Formulario>
              <Texto forte accessibilityRole="header">
                Não foi possível falar com o servidor
              </Texto>
              <Texto cor="textoSuave">Confira a internet do aparelho. O primeiro acesso precisa de conexão.</Texto>
              <Botao titulo="Tentar de novo" aoTocar={() => setSemPainel(false)} />
            </Formulario>
          ) : (
            <Painel aoFalhar={() => setSemPainel(true)} />
          )}
        </SafeAreaView>
      )}
    </ThemeProvider>
  )
}

const estilos = StyleSheet.create({ tela: { flex: 1 }, centro: { alignItems: 'center', justifyContent: 'center' } })
