import { defineConfig, devices } from '@playwright/test'

const baseURL = process.env.MOICASH_URL
if (!baseURL) throw new Error('Defina MOICASH_URL com o endereço do servidor de teste')

export default defineConfig({
  testDir: 'e2e',
  outputDir: 'node_modules/.tmp/playwright',
  timeout: 120_000,
  reporter: 'list',
  use: { baseURL, channel: process.env.MOICASH_NAVEGADOR ?? 'chrome', locale: 'pt-BR', trace: 'retain-on-failure' },
  projects: [
    { name: 'computador', use: { ...devices['Desktop Chrome'] } },
    { name: 'celular', use: { ...devices['Pixel 7'] } },
  ],
})
