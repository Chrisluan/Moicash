import * as SecureStore from 'expo-secure-store'

const opcoes = { keychainAccessible: SecureStore.AFTER_FIRST_UNLOCK_THIS_DEVICE_ONLY }

export const cofre = {
  ler: (nome: string) => SecureStore.getItemAsync(nome, opcoes),
  gravar: (nome: string, valor: string) => SecureStore.setItemAsync(nome, valor, opcoes),
  apagar: (nome: string) => SecureStore.deleteItemAsync(nome, opcoes),
}
