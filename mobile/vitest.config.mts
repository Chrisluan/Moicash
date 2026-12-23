import { fileURLToPath } from 'node:url'
import { defineConfig } from 'vitest/config'

const local = (caminho: string) => fileURLToPath(new URL(caminho, import.meta.url))

export default defineConfig({
  resolve: { alias: { '@': local('./src'), 'expo-crypto': local('./testes/cripto.ts') } },
  test: { include: ['testes/**/*.test.ts'] },
})
