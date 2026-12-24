import { expect, test } from 'vitest'
import { normalizarServidor } from '@/lib/servidor'

test.each([
  ['moicash.exemplo.com/', 'https://moicash.exemplo.com'],
  [' https://a.b:8443 ', 'https://a.b:8443'],
  ['http://127.0.0.1:5198', 'http://127.0.0.1:5198'],
  ['http://moicash.exemplo.com', null],
  ['', null],
  ['https://a.b/caminho', null],
])('%s vira %s', (texto, esperado) => {
  expect(normalizarServidor(texto)).toBe(esperado)
})
