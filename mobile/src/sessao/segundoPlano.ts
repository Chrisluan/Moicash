import * as BackgroundTask from 'expo-background-task'
import * as TaskManager from 'expo-task-manager'
import { Platform } from 'react-native'
import { abrirBanco } from '@/dados/abrir'
import { sincronizar } from '@/dados/sincronizar'
import { clienteDe, lerSalva } from '@/sessao/guardada'

const TAREFA = 'moicash.sincronizar'
const INTERVALO_MINUTOS = 15
const disponivel = Platform.OS !== 'web'

let sozinha: Promise<void> | undefined
let peloAplicativo: (() => Promise<void>) | undefined

export async function assumirSincronia(rodar: () => Promise<void>) {
  peloAplicativo = rodar
  await sozinha?.catch(() => undefined)
}

export async function agendar() {
  if (disponivel) await BackgroundTask.registerTaskAsync(TAREFA, { minimumInterval: INTERVALO_MINUTOS })
}

export async function desagendar() {
  if (disponivel && (await TaskManager.isTaskRegisteredAsync(TAREFA))) await BackgroundTask.unregisterTaskAsync(TAREFA)
}

async function sincronizarSozinha() {
  const salva = await lerSalva()
  if (!salva) return
  const banco = await abrirBanco(salva.usuarioId, salva.tenantId)
  try {
    await sincronizar(banco, clienteDe(salva), salva.tenantId, () => undefined)
  } finally {
    await banco.closeAsync()
  }
}

if (disponivel) {
  TaskManager.defineTask(TAREFA, async () => {
    try {
      if (peloAplicativo) await peloAplicativo()
      else {
        sozinha ??= sincronizarSozinha().finally(() => {
          sozinha = undefined
        })
        await sozinha
      }
      return BackgroundTask.BackgroundTaskResult.Success
    } catch {
      return BackgroundTask.BackgroundTaskResult.Failed
    }
  })
}
