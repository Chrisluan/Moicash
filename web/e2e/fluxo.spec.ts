import { randomUUID } from 'node:crypto'
import { expect, type Page, test } from '@playwright/test'

const reais = (valor: string) => new RegExp(`R\\$\\s${valor.replace(/[.,]/g, '\\$&')}`)

async function abrirConta(pagina: Page, nome: string, saldo: string) {
  await pagina.getByRole('button', { name: 'Adicionar conta' }).click()
  const janela = pagina.getByRole('dialog')
  await janela.getByLabel('Nome').fill(nome)
  await janela.getByLabel('Saldo inicial').pressSequentially(saldo)
  await janela.getByRole('button', { name: 'Salvar' }).click()
  await expect(janela).toBeHidden()
}

async function lancar(pagina: Page, tipo: string, descricao: string, valor: string, preencher?: (janela: ReturnType<Page['getByRole']>) => Promise<void>) {
  await pagina.getByRole('button', { name: 'Novo lançamento' }).first().click()
  const janela = pagina.getByRole('dialog', { name: 'Novo lançamento' })
  await janela.getByLabel('Tipo').click()
  await pagina.getByRole('option', { name: tipo }).click()
  await janela.getByLabel('Descrição').fill(descricao)
  await janela.getByLabel('Valor', { exact: true }).pressSequentially(valor)
  await preencher?.(janela)
  await janela.getByRole('button', { name: 'Salvar' }).click()
  await expect(janela).toBeHidden()
}

const saldoDe = (pagina: Page, conta: string) => pagina.getByRole('listitem').filter({ hasText: conta })

test('cadastro, conta, lançamento, confirmação, transferência e nova entrada', async ({ page }) => {
  const email = `${randomUUID()}@teste.local`
  const senha = randomUUID()

  await page.goto('/cadastrar')
  await page.getByLabel('Seu nome').fill('Ana')
  await page.getByLabel('E-mail').fill(email)
  await page.getByLabel('Senha').fill(senha)
  await page.getByLabel('Nome do espaço').fill('Casa')
  await page.locator('form').getByRole('button', { name: 'Criar conta' }).click()
  await expect(page).toHaveURL('/')

  await page.goto('/contas')
  await abrirConta(page, 'Banco', '100000')
  await abrirConta(page, 'Reserva', '0')
  await expect(saldoDe(page, 'Banco')).toContainText(reais('1.000,00'))

  await page.goto('/lancamentos')
  const noBanco = async (janela: ReturnType<Page['getByRole']>) => {
    await janela.getByLabel('Conta', { exact: true }).click()
    await page.getByRole('option', { name: 'Banco' }).click()
  }
  await lancar(page, 'Receita', 'Salário', '500000', async (janela) => {
    await noBanco(janela)
    await janela.getByLabel('Já aconteceu').click()
  })
  await lancar(page, 'Despesa', 'Aluguel', '150000', noBanco)
  await lancar(page, 'Transferência', 'Guardar', '50000', async (janela) => {
    await janela.getByLabel('Conta de origem').click()
    await page.getByRole('option', { name: 'Banco' }).click()
    await janela.getByLabel('Conta de destino').click()
    await page.getByRole('option', { name: 'Reserva' }).click()
    await janela.getByLabel('Já aconteceu').click()
  })

  await page.goto('/contas')
  await expect(saldoDe(page, 'Banco')).toContainText(reais('5.500,00'))
  await expect(saldoDe(page, 'Reserva')).toContainText(reais('500,00'))

  await page.goto('/lancamentos')
  await page.getByRole('button', { name: 'Ações de Aluguel' }).click()
  await page.getByRole('menuitem', { name: 'Confirmar' }).click()
  await page.getByRole('button', { name: 'Ações de Aluguel' }).click()
  await expect(page.getByRole('menuitem', { name: 'Confirmar' })).toHaveCount(0)
  await page.keyboard.press('Escape')

  await page.goto('/contas')
  await expect(saldoDe(page, 'Banco')).toContainText(reais('4.000,00'))
  await page.getByRole('link', { name: /Banco/ }).click()
  await expect(page.getByText('Aluguel').first()).toBeVisible()

  await page.context().clearCookies()
  await page.goto('/lancamentos')
  await expect(page).toHaveURL(/\/entrar/)
  await page.getByLabel('E-mail').fill(email)
  await page.getByLabel('Senha').fill(senha)
  await page.getByRole('button', { name: 'Entrar', exact: true }).click()
  await expect(page.getByText('Salário').first()).toBeVisible()
})
