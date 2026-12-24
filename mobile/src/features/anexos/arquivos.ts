import * as DocumentPicker from 'expo-document-picker'
import { Directory, File, Paths } from 'expo-file-system'
import * as ImagePicker from 'expo-image-picker'
import { type Arquivo, TAMANHO_MAXIMO } from '@/dados/anexos'

const TIPOS = ['application/pdf', 'image/png', 'image/jpeg', 'image/webp']
const QUALIDADE_FOTO = 0.7

const pasta = () => new Directory(Paths.cache, 'anexos')

export async function fotografar() {
  const { granted } = await ImagePicker.requestCameraPermissionsAsync()
  if (!granted) throw new Error('Permita o uso da câmera nas configurações do aparelho')
  const { assets } = await ImagePicker.launchCameraAsync({ mediaTypes: ['images'], quality: QUALIDADE_FOTO })
  if (!assets) return null
  return ler(assets[0].uri, 'comprovante.jpg', 'image/jpeg')
}

export async function escolher() {
  const { assets } = await DocumentPicker.getDocumentAsync({ type: TIPOS })
  return assets ? ler(assets[0].uri, assets[0].name, assets[0].mimeType) : null
}

export async function guardarTemporario({ nome, conteudo }: Pick<Arquivo, 'nome' | 'conteudo'>) {
  limparAbertos()
  pasta().create({ intermediates: true })
  const arquivo = new File(pasta(), nome.replace(/[^\p{L}\p{N}._-]+/gu, '_'))
  await arquivo.write(conteudo)
  return arquivo
}

export async function abrirArquivo(dados: Arquivo) {
  const arquivo = await guardarTemporario(dados)
  try {
    await arquivo.preview({ mimeType: dados.tipo })
  } catch {
    throw new Error('Nenhum aplicativo deste aparelho abre este arquivo')
  }
}

export function limparAbertos() {
  try {
    if (pasta().exists) pasta().delete()
  } catch {
    return
  }
}

async function ler(uri: string, nome: string, tipo = ''): Promise<Arquivo> {
  const copia = new File(uri)
  try {
    if (copia.size > TAMANHO_MAXIMO) throw new Error('Escolha um arquivo de até 10 MB')
    if (!TIPOS.includes(tipo)) throw new Error('Escolha um PDF ou uma imagem PNG, JPEG ou WebP')
    return { nome, tipo, conteudo: await copia.bytes() }
  } finally {
    copia.delete()
  }
}
