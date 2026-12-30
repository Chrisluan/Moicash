const dataHora = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeStyle: 'short' })
const compacto = new Intl.NumberFormat('pt-BR', { notation: 'compact', maximumFractionDigits: 1 })
const percentual = new Intl.NumberFormat('pt-BR', { style: 'percent', maximumFractionDigits: 2 })
const megabytes = new Intl.NumberFormat('pt-BR', { maximumFractionDigits: 1 })
const mesExtenso = new Intl.DateTimeFormat('pt-BR', { month: 'long', year: 'numeric' })

export function formatarDataHora(instante: string) {
  return dataHora.format(new Date(instante))
}

export function formatarMoeda(centavos: number, moeda = 'BRL') {
  return new Intl.NumberFormat('pt-BR', { style: 'currency', currency: moeda }).format(centavos / 100)
}

export function formatarPercentual(centesimos: number) {
  return percentual.format(centesimos / 10000)
}

export function formatarCompacto(centavos: number) {
  return compacto.format(centavos / 100)
}

export function formatarComSinal(centavos: number, moeda = 'BRL') {
  return `${centavos > 0 ? '+' : ''}${formatarMoeda(centavos, moeda)}`
}

/** Verde para o que é positivo, vermelho para o que é negativo; zero fica neutro. */
export function corDoValor(valor: number) {
  if (valor === 0) return ''
  return valor > 0 ? 'text-[var(--saldo-bom)]' : 'text-[var(--saldo-ruim)]'
}

export function formatarMegabytes(bytes: number) {
  return `${megabytes.format(bytes / 1024 / 1024)} MB`
}

export function formatarDocumento(documento: string) {
  return documento.length === 11
    ? documento.replace(/^(.{3})(.{3})(.{3})(.{2})$/, '$1.$2.$3-$4')
    : documento.replace(/^(.{2})(.{3})(.{3})(.{4})(.{2})$/, '$1.$2.$3/$4-$5')
}

export function formatarData(data: string) {
  const [ano, mes, dia] = data.split('-')
  return `${dia}/${mes}/${ano}`
}

export function formatarDiaMes(data: string) {
  return formatarData(data).slice(0, 5)
}

export function formatarMesCurto(data: string) {
  const [ano, mes] = data.split('-')
  return `${mes}/${ano}`
}

export function hojeIso() {
  const agora = new Date()
  return iso(agora.getFullYear(), agora.getMonth(), agora.getDate())
}

export function deslocarMes(mes: string, passos: number) {
  const [ano, numero] = mes.split('-').map(Number)
  return iso(ano, numero - 1 + passos, 1).slice(0, 7)
}

export function limitesDoMes(mes: string) {
  const [ano, numero] = mes.split('-').map(Number)
  return { de: `${mes}-01`, ate: iso(ano, numero, 0) }
}

export function formatarMes(mes: string) {
  const [ano, numero] = mes.split('-').map(Number)
  return mesExtenso.format(new Date(ano, numero - 1, 1))
}

function iso(ano: number, mes: number, dia: number) {
  const data = new Date(ano, mes, dia)
  return [data.getFullYear(), data.getMonth() + 1, data.getDate()].map((n) => String(n).padStart(2, '0')).join('-')
}
