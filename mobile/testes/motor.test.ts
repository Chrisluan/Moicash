import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { ErroApi } from '@/lib/api'
import { criarMotor } from '@/sessao/motor'

beforeEach(() => void vi.useFakeTimers())
afterEach(() => void vi.useRealTimers())

test('roda um por vez e repete quando pedido durante a execução', async () => {
  let simultaneos = 0
  let maximo = 0
  const executar = vi.fn(async () => {
    maximo = Math.max(maximo, ++simultaneos)
    await new Promise((resolver) => setTimeout(resolver, 100))
    simultaneos--
  })
  const motor = criarMotor(executar, vi.fn())
  motor.rodar()
  motor.rodar()
  motor.rodar()
  await vi.advanceTimersByTimeAsync(1_000)
  expect(executar).toHaveBeenCalledTimes(2)
  expect(maximo).toBe(1)
})

test('sem rede tenta de novo com intervalos crescentes', async () => {
  const executar = vi.fn(async () => {
    throw new TypeError('sem rede')
  })
  const motor = criarMotor(executar, vi.fn())
  motor.rodar()
  await vi.advanceTimersByTimeAsync(0)
  await vi.advanceTimersByTimeAsync(5_000)
  expect(executar).toHaveBeenCalledTimes(2)
  await vi.advanceTimersByTimeAsync(9_000)
  expect(executar).toHaveBeenCalledTimes(2)
  await vi.advanceTimersByTimeAsync(1_000)
  expect(executar).toHaveBeenCalledTimes(3)
  await motor.parar()
  await vi.advanceTimersByTimeAsync(600_000)
  expect(executar).toHaveBeenCalledTimes(3)
})

test('sessão vencida não fica tentando', async () => {
  const executar = vi.fn(async () => {
    throw new ErroApi(401, 'refresh_invalido', 'Entre novamente')
  })
  criarMotor(executar, vi.fn()).rodar()
  await vi.advanceTimersByTimeAsync(600_000)
  expect(executar).toHaveBeenCalledTimes(1)
})
