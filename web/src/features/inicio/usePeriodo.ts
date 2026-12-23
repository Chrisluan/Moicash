import { useFiltros } from '@/componentes/useFiltros'
import { limitesDoMes } from '@/lib/formatos'

export type Periodo = { de: string; ate: string }

export function usePeriodo() {
  const { mes, ler, aplicar } = useFiltros()
  const doMes = limitesDoMes(mes)
  const porDatas = ler('de') !== '' && ler('ate') !== ''
  const periodo: Periodo = porDatas ? { de: ler('de'), ate: ler('ate') } : doMes
  return { mes, doMes, porDatas, periodo, aplicar }
}
