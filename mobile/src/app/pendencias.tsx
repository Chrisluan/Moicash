import { router } from 'expo-router'
import { ActivityIndicator, View } from 'react-native'
import { Botao } from '@/componentes/Botao'
import { Formulario } from '@/componentes/Formulario'
import { Texto } from '@/componentes/Texto'
import { CartaoLancamento } from '@/features/lancamentos/CartaoLancamento'
import { EscolherVersao } from '@/features/lancamentos/EscolherVersao'
import { useCadastros, usePendencias } from '@/features/lancamentos/useDados'

export default function Pendencias() {
  const { data: linhas, error, isPending } = usePendencias()
  const { data: cadastros } = useCadastros()
  return (
    <Formulario>
      {error && <Texto cor="erro">{error.message}</Texto>}
      {isPending && <ActivityIndicator />}
      {linhas?.length === 0 && <Texto cor="textoSuave">Tudo enviado. Nada precisa da sua atenção.</Texto>}
      {linhas?.map((linha) => {
        const abrir = () => router.push({ pathname: '/lancamento', params: { id: linha.lancamento.id } })
        return linha.situacao === 'pendente' ? (
          <CartaoLancamento key={linha.lancamento.id} linha={linha} cadastros={cadastros} aoAbrir={() => !linha.excluido && abrir()} />
        ) : (
          <View key={linha.lancamento.id} style={{ gap: 12, marginBottom: 16 }}>
            <EscolherVersao linha={linha} cadastros={cadastros} />
            {linha.situacao === 'erro' && !linha.excluido && <Botao titulo="Corrigir" aoTocar={abrir} />}
          </View>
        )
      })}
    </Formulario>
  )
}
