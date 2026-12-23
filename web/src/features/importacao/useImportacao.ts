import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import { useInvalidarFinancas } from '@/features/cadastros/recursos'
import { api, ErroApi, type Esquemas, exigir } from '@/lib/api'

export type Linha = Esquemas['LinhaPrevia']
export type Escolha = 'criar' | 'casar' | 'ignorar'
export type Resultado = Esquemas['ResultadoImportacao']
export type Envio = { arquivo: File; contaId: string; inverter: boolean }
export type Decisao = { linha: Linha; escolha: Escolha; categoriaId: string | null }

const TAMANHO_MAXIMO = 5 * 1024 * 1024
const LOTE = 100

export function usePrevia(aoLer: (linhas: Linha[]) => void) {
  return useMutation({
    mutationFn: async ({ arquivo, contaId, inverter }: Envio) => {
      if (arquivo.size > TAMANHO_MAXIMO) throw new ErroApi(400, 'tamanho_invalido', 'Envie um arquivo de até 5 MB')
      const corpo = new FormData()
      corpo.append('arquivo', arquivo)
      corpo.append('inverter', String(inverter))
      if (contaId) corpo.append('contaId', contaId)
      return exigir(
        api.POST('/api/importacoes/previa', {
          body: { arquivo: arquivo.name, contaId, inverter },
          bodySerializer: () => corpo,
        }),
      )
    },
    onSuccess: ({ linhas }) => aoLer(linhas),
  })
}

export function useAplicar(aoTerminar: (resultado: Resultado) => void) {
  const invalidar = useInvalidarFinancas()
  const [enviadas, setEnviadas] = useState(0)
  const mutacao = useMutation({
    mutationFn: async (decisoes: Decisao[]) => {
      const linhas = decisoes.flatMap(montar)
      const total: Resultado = { criados: 0, casados: 0, repetidos: 0 }
      setEnviadas(0)
      for (let inicio = 0; inicio < linhas.length; inicio += LOTE) {
        const lote = linhas.slice(inicio, inicio + LOTE)
        const { criados, casados, repetidos } = await exigir(api.POST('/api/importacoes', { body: { linhas: lote } }))
        total.criados += criados
        total.casados += casados
        total.repetidos += repetidos
        setEnviadas(inicio + lote.length)
      }
      return total
    },
    onSuccess: aoTerminar,
    onSettled: invalidar,
  })
  return { ...mutacao, enviadas }
}

export function escolhaInicial({ situacao }: Linha): Escolha {
  if (situacao === 'casada') return 'casar'
  return situacao === 'nova' ? 'criar' : 'ignorar'
}

function montar({ linha: { dados, casamento }, escolha, categoriaId }: Decisao): Esquemas['LinhaImportar'][] {
  if (!dados || escolha === 'ignorar') return []
  if (escolha === 'casar') return [{ ...dados, lancamentoId: casamento?.lancamentoId ?? null }]
  const itens = dados.itens.length === 1 ? dados.itens.map((item) => ({ ...item, categoriaId })) : dados.itens
  return [{ ...dados, itens, lancamentoId: null }]
}
