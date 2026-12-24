import * as Clipboard from 'expo-clipboard'
import * as ImagePicker from 'expo-image-picker'
import { useFocusEffect } from 'expo-router'
import * as Print from 'expo-print'
import { type ComponentRef, useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { ActivityIndicator, Alert, Appearance, BackHandler, KeyboardAvoidingView, Linking, StyleSheet, View } from 'react-native'
import { WebView } from 'react-native-webview'
import { ConfirmarSaida } from '@/features/acesso/ConfirmarSaida'
import { entregarArquivo } from '@/features/painel/entregar'
import { type Atendentes, atender } from '@/features/painel/mensagens'
import { ATUALIZAR, pagina, responder, VOLTAR } from '@/features/painel/pagina'
import { usePonteSessao } from '@/features/painel/usePonteSessao'
import { mensagemDe } from '@/lib/api'
import { SERVIDOR } from '@/lib/servidor'
import { useTema } from '@/lib/tema'
import { useSessao } from '@/sessao/Sessao'

type Propriedades = { pendentes?: number; aoFalhar: () => void }

export function Painel({ pendentes = 0, aoFalhar }: Propriedades) {
  const { cores } = useTema()
  const { aberta } = useSessao()
  const servidor = aberta?.salva.servidor ?? SERVIDOR
  const visor = useRef<ComponentRef<typeof WebView>>(null)
  const [saindo, setSaindo] = useState(false)
  const [pronta, setPronta] = useState(false)
  const sessao = usePonteSessao()
  const script = useMemo(() => pagina(servidor), [servidor])

  const atendentes: Atendentes = {
    ...sessao,
    sair: () => setSaindo(true),
    fechar: () => BackHandler.exitApp(),
    camera: () => ImagePicker.requestCameraPermissionsAsync(),
    tema: ({ escolha }) => Appearance.setColorScheme(escolha === 'system' ? 'unspecified' : escolha),
    copiar: ({ texto }) => Clipboard.setStringAsync(texto),
    imprimir: ({ html }) => void Print.printAsync({ html }).catch((erro) => Alert.alert('Não foi possível imprimir', mensagemDe(erro))),
    arquivo: ({ nome, mime, conteudo }) =>
      entregarArquivo({
        nome,
        tipo: mime.split(';')[0] || 'application/octet-stream',
        conteudo: Uint8Array.from(atob(conteudo), (letra) => letra.charCodeAt(0)),
      }),
  }

  const aoReceber = async (texto: string) => {
    const atendida = await atender(texto, atendentes)
    if (atendida) visor.current?.injectJavaScript(responder(atendida.id, atendida.resposta))
  }

  useFocusEffect(
    useCallback(() => {
      visor.current?.injectJavaScript(ATUALIZAR)
      const voltar = BackHandler.addEventListener('hardwareBackPress', () => {
        visor.current?.injectJavaScript(VOLTAR)
        return true
      })
      return () => voltar.remove()
    }, []),
  )

  useEffect(() => {
    if (pendentes === 0) visor.current?.injectJavaScript(ATUALIZAR)
  }, [pendentes])

  return (
    <KeyboardAvoidingView behavior="padding" style={estilos.tela}>
      <WebView
        ref={visor}
        source={{ uri: servidor }}
        style={{ backgroundColor: cores.fundo }}
        originWhitelist={['https://*', 'http://localhost:*']}
        injectedJavaScriptBeforeContentLoaded={script}
        setSupportMultipleWindows={false}
        overScrollMode="never"
        bounces={false}
        onMessage={({ nativeEvent }) => {
          if (nativeEvent.url.startsWith(servidor)) void aoReceber(nativeEvent.data)
        }}
        onShouldStartLoadWithRequest={({ url }) => {
          if (url === servidor || url.startsWith(`${servidor}/`)) return true
          if (/^(https?|mailto|tel):/.test(url)) void Linking.openURL(url).catch(() => undefined)
          return false
        }}
        onLoadEnd={() => setPronta(true)}
        onError={aoFalhar}
        onHttpError={({ nativeEvent }) => {
          if (nativeEvent.statusCode >= 500) aoFalhar()
        }}
        onRenderProcessGone={() => visor.current?.reload()}
        onContentProcessDidTerminate={() => visor.current?.reload()}
      />
      {!pronta && (
        <View style={[StyleSheet.absoluteFill, estilos.centro, { backgroundColor: cores.fundo }]}>
          <ActivityIndicator accessibilityLabel="Abrindo" color={cores.texto} />
        </View>
      )}
      {aberta && <ConfirmarSaida aberta={saindo} aoFechar={() => setSaindo(false)} />}
    </KeyboardAvoidingView>
  )
}

const estilos = StyleSheet.create({ tela: { flex: 1 }, centro: { alignItems: 'center', justifyContent: 'center' } })
