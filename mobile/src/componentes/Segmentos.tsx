import { Pressable, StyleSheet, View } from 'react-native'
import type { Opcao } from '@/componentes/Seletor'
import { Texto } from '@/componentes/Texto'
import { useTema } from '@/lib/tema'

type Propriedades = { rotulo: string; valor: string; opcoes: Opcao[]; aoMudar: (valor: string) => void }

export function Segmentos({ rotulo, valor, opcoes, aoMudar }: Propriedades) {
  const { cores } = useTema()
  return (
    <View accessibilityRole="radiogroup" accessibilityLabel={rotulo} style={[estilos.grupo, { backgroundColor: cores.suave }]}>
      {opcoes.map((opcao) => {
        const ativo = opcao.valor === valor
        return (
          <Pressable
            key={opcao.valor}
            accessibilityRole="radio"
            accessibilityLabel={opcao.rotulo}
            accessibilityState={{ checked: ativo }}
            onPress={() => aoMudar(opcao.valor)}
            style={[estilos.item, ativo && { backgroundColor: cores.primaria }]}
          >
            <Texto tamanho="pequeno" forte cor={ativo ? 'sobrePrimaria' : 'texto'} numberOfLines={1}>
              {opcao.rotulo}
            </Texto>
          </Pressable>
        )
      })}
    </View>
  )
}

const estilos = StyleSheet.create({
  grupo: { flexDirection: 'row', borderRadius: 10, padding: 4, gap: 4 },
  item: { flex: 1, minHeight: 40, borderRadius: 8, alignItems: 'center', justifyContent: 'center', paddingHorizontal: 4 },
})
