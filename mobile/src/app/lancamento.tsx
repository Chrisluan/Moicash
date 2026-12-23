import { router, Stack, useLocalSearchParams } from 'expo-router'
import { ActivityIndicator } from 'react-native'
import { Formulario } from '@/componentes/Formulario'
import { Texto } from '@/componentes/Texto'
import { EscolherVersao } from '@/features/lancamentos/EscolherVersao'
import { FormularioLancamento } from '@/features/lancamentos/FormularioLancamento'
import { useCadastros, useLancamento } from '@/features/lancamentos/useDados'

export default function TelaLancamento() {
  const { id } = useLocalSearchParams<{ id?: string }>()
  const { data: linha, isPending, error } = useLancamento(id)
  const { data: cadastros, error: erroCadastros } = useCadastros()
  const voltar = () => (router.canGoBack() ? router.back() : router.replace('/'))
  const falha = error ?? erroCadastros
  const lancamento = linha?.lancamento
  const fixo = lancamento?.estornado || lancamento?.estornoDeId

  return (
    <Formulario>
      <Stack.Screen options={{ title: id ? 'Lançamento' : 'Novo lançamento' }} />
      {falha ? (
        <Texto cor="erro">{falha.message}</Texto>
      ) : isPending || !cadastros ? (
        <ActivityIndicator />
      ) : id && !linha ? (
        <Texto cor="textoSuave">Este lançamento não existe mais.</Texto>
      ) : cadastros.contas.length === 0 ? (
        <Texto cor="textoSuave">Nenhuma conta neste aparelho ainda. Sincronize com internet ou crie a primeira conta no site.</Texto>
      ) : linha?.situacao === 'conflito' ? (
        <EscolherVersao linha={linha} cadastros={cadastros} aoTerminar={voltar} />
      ) : fixo ? (
        <Texto cor="textoSuave">Lançamento estornado não pode ser alterado.</Texto>
      ) : (
        <>
          {linha?.situacao === 'erro' && <Texto cor="erro">Recusado: {linha.mensagem}. Corrija e salve de novo.</Texto>}
          <FormularioLancamento key={lancamento?.id ?? 'novo'} lancamento={lancamento} cadastros={cadastros} aoTerminar={voltar} />
        </>
      )}
    </Formulario>
  )
}
