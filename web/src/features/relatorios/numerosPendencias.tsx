import { Dinheiro } from '@/componentes/Dinheiro'
import type { Esquemas } from '@/lib/api'

export function numerosPendencias(total: Esquemas['TotalPendencias']) {
  const pagar = (valor: number) => <Dinheiro centavos={0 - valor} moeda={total.moeda} saida />
  const receber = (valor: number) => <Dinheiro centavos={valor} moeda={total.moeda} />
  return [
    { rotulo: 'A pagar', valor: pagar(total.pagarVencidoCentavos + total.pagarAVencerCentavos) },
    { rotulo: 'A pagar vencido', valor: pagar(total.pagarVencidoCentavos) },
    { rotulo: 'A receber', valor: receber(total.receberVencidoCentavos + total.receberAVencerCentavos) },
    { rotulo: 'A receber vencido', valor: receber(total.receberVencidoCentavos) },
  ]
}
