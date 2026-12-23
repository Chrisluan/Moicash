import { deleteDatabaseAsync, openDatabaseAsync, type SQLiteDatabase } from 'expo-sqlite'
import { Platform } from 'react-native'
import { preparar } from '@/dados/banco'
import { novaChave } from '@/lib/ids'
import { cofre } from '@/sessao/cofre'

const final = (id: string) => id.replaceAll('-', '').slice(-16)
const nomeDe = (usuarioId: string, tenantId: string) => `financas-${final(usuarioId)}-${final(tenantId)}`

export async function abrirBanco(usuarioId: string, tenantId: string) {
  const nome = nomeDe(usuarioId, tenantId)
  const banco = await openDatabaseAsync(`${nome}.db`)
  try {
    if (Platform.OS !== 'web') await criptografar(banco, nome)
    await preparar(banco)
    return banco
  } catch (erro) {
    await banco.closeAsync()
    throw erro
  }
}

export async function apagarBanco(usuarioId: string, tenantId: string) {
  const nome = nomeDe(usuarioId, tenantId)
  await deleteDatabaseAsync(`${nome}.db`)
  await cofre.apagar(nome)
}

async function criptografar(banco: SQLiteDatabase, nome: string) {
  let chave = await cofre.ler(nome)
  if (!chave) {
    chave = novaChave()
    await cofre.gravar(nome, chave)
  }
  await banco.execAsync(`PRAGMA key = "x'${chave}'"`)
  const cifra = await banco.getFirstAsync<{ cipher_version: string }>('PRAGMA cipher_version')
  if (!cifra?.cipher_version) throw new Error('Este aplicativo foi montado sem criptografia do banco local')
}
