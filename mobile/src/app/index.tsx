import { addNetworkStateListener, useNetworkState } from 'expo-network'
import { useEffect, useState } from 'react'
import { StyleSheet, View } from 'react-native'
import { SafeAreaView } from 'react-native-safe-area-context'
import { Faixa } from '@/componentes/Faixa'
import { AvisoSincronia } from '@/features/lancamentos/AvisoSincronia'
import { ListaDoAparelho } from '@/features/lancamentos/ListaDoAparelho'
import { useEstado } from '@/features/lancamentos/useDados'
import { Painel } from '@/features/painel/Painel'
import { useTema } from '@/lib/tema'
import { useSessao } from '@/sessao/Sessao'

export default function Inicio() {
  const { cores } = useTema()
  const { precisaEntrar } = useSessao()
  const estado = useEstado()
  const semRede = useNetworkState().isConnected === false
  const [noAparelho, setNoAparelho] = useState(false)
  const naoEnviados = (estado?.pendentes ?? 0) + (estado?.atencao ?? 0)

  useEffect(() => {
    const rede = addNetworkStateListener(({ isConnected }) => isConnected && setNoAparelho(false))
    return () => rede.remove()
  }, [])

  if (noAparelho) return <ListaDoAparelho aoAbrirPainel={() => setNoAparelho(false)} />

  return (
    <SafeAreaView style={[estilos.tela, { backgroundColor: cores.fundo }]}>
      {semRede ? (
        <View style={estilos.aviso}>
          <Faixa texto="Sem internet. Toque para lançar e consultar neste aparelho." aoTocar={() => setNoAparelho(true)} />
        </View>
      ) : (
        (naoEnviados > 0 || precisaEntrar) && (
          <View style={estilos.aviso}>
            <AvisoSincronia />
          </View>
        )
      )}
      <Painel pendentes={naoEnviados} aoFalhar={() => setNoAparelho(true)} />
    </SafeAreaView>
  )
}

const estilos = StyleSheet.create({ tela: { flex: 1 }, aviso: { paddingHorizontal: 12, paddingVertical: 8 } })
