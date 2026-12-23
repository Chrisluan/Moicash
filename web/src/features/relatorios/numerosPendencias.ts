import type { Esquemas } from '@/lib/api'
import { formatarMoeda } from '@/lib/formatos'

export function numerosPendencias(total: Esquemas['TotalPendencias']) {
  const formatar = (valor: number) => formatarMoeda(valor, total.moeda)
  return [
    { rotulo: 'A pagar', valor: formatar(0 - total.pagarVencidoCentavos - total.pagarAVencerCentavos) },
    { rotulo: 'A pagar vencido', valor: formatar(0 - total.pagarVencidoCentavos) },
    { rotulo: 'A receber', valor: formatar(total.receberVencidoCentavos + total.receberAVencerCentavos) },
    { rotulo: 'A receber vencido', valor: formatar(total.receberVencidoCentavos) },
  ]
}
