import { useState } from 'react'
import { FlatList, Modal, Pressable, StyleSheet } from 'react-native'
import { SafeAreaView } from 'react-native-safe-area-context'
import { Botao } from '@/componentes/Botao'
import { Campo, Moldura } from '@/componentes/Campo'
import { Texto } from '@/componentes/Texto'
import { useTema } from '@/lib/tema'

export type Opcao = { valor: string; rotulo: string }

type Propriedades = {
  rotulo: string
  valor: string
  opcoes: Opcao[]
  aoMudar: (valor: string) => void
  vazio?: string
  erro?: string
  ajuda?: string
}

const MINIMO_PARA_BUSCA = 8
const simples = (texto: string) => texto.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase()

export function Seletor({ rotulo, valor, opcoes, aoMudar, vazio, erro, ajuda }: Propriedades) {
  const { cores } = useTema()
  const [aberto, setAberto] = useState(false)
  const [busca, setBusca] = useState('')
  const escolhida = opcoes.find((opcao) => opcao.valor === valor)
  const todas = vazio === undefined ? opcoes : [{ valor: '', rotulo: vazio }, ...opcoes]
  const visiveis = busca ? todas.filter((opcao) => simples(opcao.rotulo).includes(simples(busca))) : todas
  const texto = escolhida?.rotulo ?? vazio ?? 'Escolher'
  const fechar = () => {
    setAberto(false)
    setBusca('')
  }

  return (
    <Moldura rotulo={rotulo} erro={erro} ajuda={ajuda}>
      <Pressable
        accessibilityRole="button"
        accessibilityLabel={`${rotulo}: ${texto}`}
        onPress={() => setAberto(true)}
        style={[estilos.campo, { borderColor: erro ? cores.erro : cores.borda, backgroundColor: cores.cartao }]}
      >
        <Texto cor={escolhida ? 'texto' : 'textoSuave'} numberOfLines={1} style={estilos.cresce}>
          {texto}
        </Texto>
        <Texto cor="textoSuave">▾</Texto>
      </Pressable>
      <Modal visible={aberto} animationType="slide" onRequestClose={fechar}>
        <SafeAreaView style={[estilos.tela, { backgroundColor: cores.fundo }]}>
          <Texto tamanho="titulo" forte accessibilityRole="header">
            {rotulo}
          </Texto>
          {todas.length > MINIMO_PARA_BUSCA && <Campo rotulo="Buscar" value={busca} onChangeText={setBusca} autoCorrect={false} />}
          <FlatList
            data={visiveis}
            keyExtractor={(opcao) => opcao.valor}
            keyboardShouldPersistTaps="handled"
            style={estilos.cresce}
            ListEmptyComponent={<Texto cor="textoSuave">Nada encontrado.</Texto>}
            renderItem={({ item }) => (
              <Pressable
                accessibilityRole="button"
                accessibilityLabel={item.rotulo}
                accessibilityState={{ selected: item.valor === valor }}
                onPress={() => {
                  aoMudar(item.valor)
                  fechar()
                }}
                style={[estilos.opcao, { borderColor: cores.borda }]}
              >
                <Texto forte={item.valor === valor} style={estilos.cresce}>
                  {item.rotulo}
                </Texto>
                {item.valor === valor && <Texto forte>✓</Texto>}
              </Pressable>
            )}
          />
          <Botao titulo="Fechar" variante="contorno" aoTocar={fechar} />
        </SafeAreaView>
      </Modal>
    </Moldura>
  )
}

const estilos = StyleSheet.create({
  campo: {
    minHeight: 48,
    borderWidth: 1,
    borderRadius: 10,
    paddingHorizontal: 12,
    flexDirection: 'row',
    alignItems: 'center',
    gap: 8,
  },
  cresce: { flex: 1 },
  tela: { flex: 1, padding: 16, gap: 12 },
  opcao: { minHeight: 48, borderBottomWidth: StyleSheet.hairlineWidth, flexDirection: 'row', alignItems: 'center', gap: 8 },
})
