import { criarCliente } from '@/lib/api'
import { cofre } from '@/sessao/cofre'

export type Salva = {
  servidor: string
  email: string
  usuarioId: string
  tenantId: string
  nomeEspaco: string
  guardados: string[]
  refresh: string
}

const NOME = 'moicash.sessao'

export async function lerSalva() {
  const texto = await cofre.ler(NOME)
  return texto ? (JSON.parse(texto) as Salva) : null
}

export const gravarSalva = (salva: Salva) => cofre.gravar(NOME, JSON.stringify(salva))

export const apagarSalva = () => cofre.apagar(NOME)

export function clienteDe(salva: Salva, acesso?: string) {
  return criarCliente(
    {
      servidor: salva.servidor,
      refresh: salva.refresh,
      aoRenovar: (refresh) => {
        salva.refresh = refresh
        return gravarSalva(salva)
      },
    },
    acesso,
  )
}
