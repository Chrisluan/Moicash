import { router } from 'expo-router'
import { useState } from 'react'
import { ActivityIndicator, RefreshControl, SectionList, StyleSheet, View } from 'react-native'
import { SafeAreaView } from 'react-native-safe-area-context'
import { Botao } from '@/componentes/Botao'
import { Faixa } from '@/componentes/Faixa'
import { NavegadorMes } from '@/componentes/NavegadorMes'
import { Texto } from '@/componentes/Texto'
import { confirmarLancamento, type Lancamento, type Linha } from '@/dados/lancamentos'
import { AvisoSincronia } from '@/features/lancamentos/AvisoSincronia'
import { CartaoLancamento } from '@/features/lancamentos/CartaoLancamento'
import { useCadastros, useEstado, useGravar, usePeriodo } from '@/features/lancamentos/useDados'
import { formatarDia, hojeIso } from '@/lib/formatos'
import { useTema } from '@/lib/tema'
import { useAberta, useSessao } from '@/sessao/Sessao'

export function ListaDoAparelho({ aoAbrirPainel }: { aoAbrirPainel: () => void }) {
  const { cores } = useTema()
  const { salva } = useAberta()
  const { sincronia, sincronizarAgora } = useSessao()
  const [mes, setMes] = useState(() => hojeIso().slice(0, 7))
  const { data: linhas, error, isPending } = usePeriodo(mes)
  const { data: cadastros } = useCadastros()
  const primeiraVez = useEstado()?.sincronizadoEm === null
  const confirmar = useGravar<Lancamento>((banco, lancamento) => confirmarLancamento(banco, lancamento, hojeIso()))

  return (
    <SafeAreaView style={[estilos.tela, { backgroundColor: cores.fundo }]}>
      <View style={estilos.topo}>
        <View style={estilos.linha}>
          <Texto tamanho="titulo" forte numberOfLines={1} accessibilityRole="header" style={estilos.cresce}>
            {salva.nomeEspaco}
          </Texto>
          <Botao titulo="Conta" variante="contorno" aoTocar={() => router.push('/conta')} />
        </View>
        <NavegadorMes mes={mes} aoMudar={setMes} />
        <Faixa texto="Mostrando o que está neste aparelho. Toque para abrir o painel completo." aoTocar={aoAbrirPainel} />
        <AvisoSincronia />
        {(error ?? confirmar.error) && <Texto cor="erro">{(error ?? confirmar.error)!.message}</Texto>}
      </View>
      <SectionList
        style={estilos.cresce}
        contentContainerStyle={estilos.lista}
        sections={porDia(linhas ?? [])}
        keyExtractor={(linha) => linha.lancamento.id}
        stickySectionHeadersEnabled={false}
        refreshControl={<RefreshControl refreshing={sincronia.sincronizando} onRefresh={sincronizarAgora} />}
        renderSectionHeader={({ section }) => (
          <Texto tamanho="pequeno" cor="textoSuave" forte style={estilos.dia}>
            {section.title}
          </Texto>
        )}
        renderItem={({ item }) => (
          <CartaoLancamento
            linha={item}
            cadastros={cadastros}
            aoAbrir={() => router.push({ pathname: '/lancamento', params: { id: item.lancamento.id } })}
            aoConfirmar={() => confirmar.mutate(item.lancamento)}
          />
        )}
        ListEmptyComponent={
          isPending || (primeiraVez && sincronia.sincronizando) ? (
            <View style={estilos.vazio}>
              <ActivityIndicator color={cores.texto} />
              <Texto cor="textoSuave">Baixando seus dados…</Texto>
            </View>
          ) : (
            <Texto cor="textoSuave" style={estilos.vazio}>
              Nenhum lançamento neste mês.
            </Texto>
          )
        }
      />
      <View style={[estilos.rodape, { borderColor: cores.borda }]}>
        <Botao titulo="Saldos" variante="contorno" aoTocar={() => router.push('/saldos')} />
        <View style={estilos.cresce}>
          <Botao titulo="Novo lançamento" aoTocar={() => router.push('/lancamento')} />
        </View>
      </View>
    </SafeAreaView>
  )
}

function porDia(linhas: Linha[]) {
  const dias = new Map<string, Linha[]>()
  for (const linha of linhas) {
    const data = linha.lancamento.dataEfetiva ?? linha.lancamento.dataPrevista
    dias.set(data, [...(dias.get(data) ?? []), linha])
  }
  return [...dias].map(([data, itens]) => ({ title: formatarDia(data), data: itens }))
}

const estilos = StyleSheet.create({
  tela: { flex: 1 },
  topo: { paddingHorizontal: 16, paddingTop: 12, gap: 8 },
  linha: { flexDirection: 'row', alignItems: 'center', gap: 8 },
  cresce: { flex: 1 },
  lista: { paddingHorizontal: 16, paddingBottom: 16 },
  dia: { marginTop: 12, marginBottom: 6 },
  vazio: { paddingVertical: 48, alignItems: 'center', gap: 12, textAlign: 'center' },
  rodape: { padding: 12, borderTopWidth: 1, flexDirection: 'row', gap: 8 },
})
