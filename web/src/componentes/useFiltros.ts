import { useSearchParams } from 'react-router'
import { hojeIso } from '@/lib/formatos'

const MES_VALIDO = /^\d{4}-(0[1-9]|1[0-2])$/

export function useFiltros() {
  const [parametros, setParametros] = useSearchParams()
  const informado = parametros.get('mes') ?? ''
  const mes = MES_VALIDO.test(informado) ? informado : hojeIso().slice(0, 7)

  const mudar = (nome: string, valor: string) =>
    setParametros(
      (atuais) => {
        if (valor) atuais.set(nome, valor)
        else atuais.delete(nome)
        return atuais
      },
      { replace: true },
    )

  return { mes, ler: (nome: string) => parametros.get(nome) ?? '', mudar }
}
