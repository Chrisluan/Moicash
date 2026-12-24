import { router, Stack, useLocalSearchParams } from 'expo-router'
import { useState } from 'react'
import { ActivityIndicator, FlatList, Pressable, StyleSheet, View } from 'react-native'
import { SafeAreaView } from 'react-native-safe-area-context'
import { NavegadorMes } from '@/componentes/NavegadorMes'
import { Texto } from '@/componentes/Texto'
import { useExtrato } from '@/features/contas/useContas'
import { formatarComSinal, formatarData, formatarMoeda, hojeIso } from '@/lib/formatos'
import { useTema } from '@/lib/tema'

export default function Extrato() {
  const { cores } = useTema()
  const { id } = useLocalSearchParams<{ id: string }>()
  const [mes, setMes] = useState(() => hojeIso().slice(0, 7))
  const { data: extrato, error, isPending } = useExtrato(id, mes)
  const moeda = extrato?.conta.moeda
  return (
    <SafeAreaView edges={['bottom', 'left', 'right']} style={[estilos.tela, { backgroundColor: cores.fundo }]}>
      <Stack.Screen options={{ title: extrato?.conta.nome ?? 'Extrato' }} />
      <View style={estilos.topo}>
        <NavegadorMes mes={mes} aoMudar={setMes} />
        {error && <Texto cor="erro">{error.message}</Texto>}
        {extrato && (
          <View style={[estilos.resumo, { backgroundColor: cores.suave }]}>
            <Resumo rotulo="Saldo anterior" valor={formatarMoeda(extrato.anteriorCentavos, moeda)} />
            <Resumo rotulo="Saldo no fim" valor={formatarMoeda(extrato.finalCentavos, moeda)} />
          </View>
        )}
      </View>
      <FlatList
        data={extrato?.linhas ?? []}
        keyExtractor={(linha) => linha.lancamento.id}
        contentContainerStyle={estilos.lista}
        ListEmptyComponent={
          isPending ? (
            <ActivityIndicator color={cores.texto} />
          ) : (
            <Texto cor="textoSuave" style={estilos.vazio}>
              {extrato === null ? 'Esta conta não existe mais.' : 'Nada confirmado nesta conta neste mês.'}
            </Texto>
          )
        }
        renderItem={({ item: { lancamento, valorCentavos, saldoCentavos } }) => {
          const valor = formatarComSinal(valorCentavos, moeda)
          return (
            <Pressable
              accessibilityRole="button"
              accessibilityLabel={`${lancamento.descricao}, ${valor}`}
              onPress={() => router.push({ pathname: '/lancamento', params: { id: lancamento.id } })}
              style={[estilos.linha, { borderColor: cores.borda }]}
            >
              <View style={estilos.cresce}>
                <Texto forte numberOfLines={1}>
                  {lancamento.descricao}
                </Texto>
                <Texto tamanho="pequeno" cor="textoSuave">
                  {formatarData(lancamento.dataEfetiva!)}
                </Texto>
              </View>
              <View style={estilos.valores}>
                <Texto forte cor={valorCentavos > 0 ? 'receita' : 'texto'}>
                  {valor}
                </Texto>
                <Texto tamanho="pequeno" cor={saldoCentavos < 0 ? 'erro' : 'textoSuave'}>
                  {formatarMoeda(saldoCentavos, moeda)}
                </Texto>
              </View>
            </Pressable>
          )
        }}
      />
    </SafeAreaView>
  )
}

function Resumo({ rotulo, valor }: { rotulo: string; valor: string }) {
  return (
    <View style={estilos.cresce}>
      <Texto tamanho="pequeno" cor="textoSuave">
        {rotulo}
      </Texto>
      <Texto forte>{valor}</Texto>
    </View>
  )
}

const estilos = StyleSheet.create({
  tela: { flex: 1 },
  topo: { paddingHorizontal: 16, paddingTop: 8, gap: 8 },
  resumo: { flexDirection: 'row', gap: 12, borderRadius: 12, padding: 12 },
  lista: { paddingHorizontal: 16, paddingBottom: 16 },
  vazio: { paddingVertical: 48, textAlign: 'center' },
  linha: { minHeight: 60, paddingVertical: 10, borderBottomWidth: StyleSheet.hairlineWidth, flexDirection: 'row', alignItems: 'center', gap: 12 },
  cresce: { flex: 1 },
  valores: { alignItems: 'flex-end' },
})
