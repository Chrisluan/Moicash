export type Faixa = 'bom' | 'atencao' | 'ruim'

export const coresFaixa: Record<Faixa, string> = {
  bom: 'var(--saldo-bom)',
  atencao: 'var(--saldo-atencao)',
  ruim: 'var(--saldo-ruim)',
}

export function faixaDoSaldo(saldo: number, minimo: number): Faixa {
  if (saldo < 0) return 'ruim'
  return saldo < minimo ? 'atencao' : 'bom'
}

export function trechosDoSaldo(saldos: number[], minimo: number) {
  const passos = saldos.length - 1
  const trechos: { inicio: number; fim: number; faixa: Faixa }[] = []
  for (let dia = 0; dia < passos; dia++) {
    const [antes, depois] = [saldos[dia], saldos[dia + 1]]
    const cruzamentos = [minimo, 0]
      .map((nivel) => (antes - nivel) / (antes - depois))
      .filter((fracao) => fracao > 0 && fracao < 1)
      .toSorted((a, b) => a - b)
    const cortes = [0, ...cruzamentos, 1]
    for (let corte = 1; corte < cortes.length; corte++) {
      const [de, ate] = [cortes[corte - 1], cortes[corte]]
      const faixa = faixaDoSaldo(antes + (depois - antes) * ((de + ate) / 2), minimo)
      const ultimo = trechos.at(-1)
      if (ultimo?.faixa === faixa) ultimo.fim = (dia + ate) / passos
      else trechos.push({ inicio: (dia + de) / passos, fim: (dia + ate) / passos, faixa })
    }
  }
  return trechos
}
