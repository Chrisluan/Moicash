import { ErroApi } from '@/lib/api'

export type EstadoSincronia = { sincronizando: boolean; erro: unknown }

const ESPERA_INICIAL_MS = 5_000
const ESPERA_MAXIMA_MS = 300_000

export function criarMotor(executar: () => Promise<void>, aoEstado: (estado: EstadoSincronia) => void) {
  let atual: Promise<void> | undefined
  let repetir = false
  let parado = false
  let falhas = 0
  let espera: ReturnType<typeof setTimeout> | undefined

  const executarUma = async () => {
    aoEstado({ sincronizando: true, erro: null })
    let falha: unknown = null
    try {
      await executar()
      falhas = 0
    } catch (erro) {
      falha = erro
    }
    atual = undefined
    if (parado) return
    aoEstado({ sincronizando: false, erro: falha })
    if (!falha && repetir) void rodar()
    if (falha && !(falha instanceof ErroApi && falha.status === 401)) {
      espera = setTimeout(rodar, Math.min(ESPERA_INICIAL_MS * 2 ** falhas++, ESPERA_MAXIMA_MS))
    }
  }

  async function rodar(): Promise<void> {
    if (parado) return
    if (atual) {
      repetir = true
      return atual
    }
    repetir = false
    clearTimeout(espera)
    atual = executarUma()
    return atual
  }

  const parar = async () => {
    parado = true
    clearTimeout(espera)
    await atual
  }

  return { rodar, parar }
}
