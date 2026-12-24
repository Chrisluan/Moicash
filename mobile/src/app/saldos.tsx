import { router } from 'expo-router'
import { ActivityIndicator, Pressable, StyleSheet, View } from 'react-native'
import { Formulario } from '@/componentes/Formulario'
import { Texto } from '@/componentes/Texto'
import { AvisoSincronia } from '@/features/lancamentos/AvisoSincronia'
import type { SaldoConta } from '@/dados/saldos'
import { useSaldos } from '@/features/contas/useContas'
import { formatarMoeda } from '@/lib/formatos'
import { useTema } from '@/lib/tema'

export default function Saldos() {
  const { cores } = useTema()
  const { data: saldos, error, isPending } = useSaldos()
  return (
    <Formulario>
      <AvisoSincronia />
      {error && <Texto cor="erro">{error.message}</Texto>}
      {isPending && <ActivityIndicator color={cores.texto} />}
      {saldos?.length === 0 && <Texto cor="textoSuave">Nenhuma conta neste aparelho ainda. Sincronize com internet ou crie a primeira conta no site.</Texto>}
      {totalizar(saldos ?? []).map(([moeda, total]) => (
        <View key={moeda} style={[estilos.total, { backgroundColor: cores.suave }]}>
          <Texto tamanho="pequeno" cor="textoSuave">
            {moeda === 'BRL' ? 'Saldo total' : `Saldo total em ${moeda}`}
          </Texto>
          <Texto tamanho="titulo" forte cor={total < 0 ? 'erro' : 'texto'}>
            {formatarMoeda(total, moeda)}
          </Texto>
        </View>
      ))}
      {saldos?.map(({ conta, saldoCentavos }) => {
        const valor = formatarMoeda(saldoCentavos, conta.moeda)
        return (
          <Pressable
            key={conta.id}
            accessibilityRole="button"
            accessibilityLabel={`${conta.nome}, ${valor}. Ver extrato`}
            onPress={() => router.push({ pathname: '/extrato', params: { id: conta.id } })}
            style={[estilos.conta, { borderColor: cores.borda, backgroundColor: cores.cartao }]}
          >
            <Texto forte numberOfLines={1} style={estilos.cresce}>
              {conta.nome}
            </Texto>
            <Texto forte cor={saldoCentavos < 0 ? 'erro' : 'texto'}>
              {valor}
            </Texto>
            <Texto cor="textoSuave">›</Texto>
          </Pressable>
        )
      })}
      <Texto tamanho="pequeno" cor="textoSuave">
        Conta só o que já foi confirmado, inclusive o que ainda falta enviar deste aparelho.
      </Texto>
    </Formulario>
  )
}

function totalizar(saldos: SaldoConta[]) {
  const totais = new Map<string, number>()
  for (const { conta, saldoCentavos } of saldos) {
    if (conta.incluirNoTotal) totais.set(conta.moeda, (totais.get(conta.moeda) ?? 0) + saldoCentavos)
  }
  return [...totais]
}

const estilos = StyleSheet.create({
  total: { borderRadius: 12, padding: 16, gap: 4 },
  conta: { minHeight: 56, borderWidth: 1, borderRadius: 12, padding: 12, flexDirection: 'row', alignItems: 'center', gap: 8 },
  cresce: { flex: 1 },
})
