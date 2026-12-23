import { useSearchParams } from 'react-router'
import { hojeIso } from '@/lib/formatos'

const MES_VALIDO = /^\d{4}-(0[1-9]|1[0-2])$/

export function useFiltros() {
  const [parametros, setParametros] = useSearchParams()
  const informado = parametros.get('mes') ?? ''
  const mes = MES_VALIDO.test(informado) ? informado : hojeIso().slice(0, 7)

  const aplicar = (valores: Record<string, string>) =>
    setParametros(
      (atuais) => {
        for (const [nome, valor] of Object.entries(valores)) {
          if (valor) atuais.set(nome, valor)
          else atuais.delete(nome)
        }
        return atuais
      },
      { replace: true },
    )
  const mudar = (nome: string, valor: string) => aplicar({ [nome]: valor })

  return { mes, ler: (nome: string) => parametros.get(nome) ?? '', mudar, aplicar }
}
