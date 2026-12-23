const dataHora = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeStyle: 'short' })
const mesExtenso = new Intl.DateTimeFormat('pt-BR', { month: 'long', year: 'numeric' })

export function formatarDataHora(instante: string) {
  return dataHora.format(new Date(instante))
}

export function formatarMoeda(centavos: number, moeda = 'BRL') {
  return new Intl.NumberFormat('pt-BR', { style: 'currency', currency: moeda }).format(centavos / 100)
}

export function formatarComSinal(centavos: number, moeda = 'BRL') {
  return `${centavos > 0 ? '+' : ''}${formatarMoeda(centavos, moeda)}`
}

export function formatarData(data: string) {
  const [ano, mes, dia] = data.split('-')
  return `${dia}/${mes}/${ano}`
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
