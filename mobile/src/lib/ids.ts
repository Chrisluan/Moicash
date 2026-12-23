import { getRandomBytes } from 'expo-crypto'
import { v7 } from 'uuid'

export function novoId() {
  return v7({ random: getRandomBytes(16) })
}

export function novaChave() {
  return [...getRandomBytes(32)].map((byte) => byte.toString(16).padStart(2, '0')).join('')
}
