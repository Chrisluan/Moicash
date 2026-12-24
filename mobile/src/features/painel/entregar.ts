import { Directory, File } from 'expo-file-system'
import * as Sharing from 'expo-sharing'
import { Alert, Platform } from 'react-native'
import { abrirArquivo, guardarTemporario } from '@/features/anexos/arquivos'

const DOCUMENTOS = 'content://com.android.externalstorage.documents/document/primary%3ADocuments'

type Recebido = { nome: string; tipo: string; conteudo: Uint8Array }

export function entregarArquivo(arquivo: Recebido) {
  const tentar = (acao: () => Promise<unknown>) => () =>
    void acao().catch((erro: Error) => Alert.alert('Não foi possível concluir', erro.message))
  const compartilhar = { text: 'Compartilhar', onPress: tentar(() => compartilharArquivo(arquivo)) }
  const abrir = { text: 'Abrir', onPress: tentar(() => abrirArquivo(arquivo)) }
  const salvar = { text: 'Salvar', onPress: tentar(() => salvarArquivo(arquivo)) }
  Alert.alert('Arquivo pronto', arquivo.nome, Platform.OS === 'android' ? [salvar, compartilhar, abrir] : [compartilhar, abrir], { cancelable: true })
}

async function compartilharArquivo(arquivo: Recebido) {
  const { uri } = await guardarTemporario(arquivo)
  await Sharing.shareAsync(uri, { mimeType: arquivo.tipo, dialogTitle: arquivo.nome })
}

async function salvarArquivo({ nome, tipo, conteudo }: Recebido) {
  const pasta = await escolherPasta()
  if (!pasta) return
  const destino: File = pasta.createFile(nome, tipo)
  await destino.write(conteudo)
  Alert.alert('Arquivo salvo', nome)
}

async function escolherPasta() {
  try {
    return await Directory.pickDirectoryAsync(DOCUMENTOS)
  } catch {
    return null
  }
}
