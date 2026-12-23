const mesExtenso = new Intl.DateTimeFormat('pt-BR', { month: 'long', year: 'numeric' })
const diaExtenso = new Intl.DateTimeFormat('pt-BR', { weekday: 'short', day: '2-digit', month: 'short' })
const dataHora = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeStyle: 'short' })

export function formatarMoeda(centavos: number, moeda = 'BRL') {
  return new Intl.NumberFormat('pt-BR', { style: 'currency', currency: moeda }).format(centavos / 100)
}

export function formatarComSinal(centavos: number, moeda = 'BRL') {
  return `${centavos > 0 ? '+' : ''}${formatarMoeda(centavos, moeda)}`
}

export function formatarDataHora(instante: string) {
  return dataHora.format(new Date(instante))
}

export function formatarData(data: string) {
  const [ano, mes, dia] = data.split('-')
  return `${dia}/${mes}/${ano}`
}

export function formatarDia(data: string) {
  return diaExtenso.format(comoData(data))
}

export function formatarMes(mes: string) {
  return mesExtenso.format(comoData(`${mes}-01`))
}

export function lerData(texto: string) {
  const partes = /^(\d{2})\/(\d{2})\/(\d{4})$/.exec(texto)
  if (!partes) return null
  const data = `${partes[3]}-${partes[2]}-${partes[1]}`
  return iso(comoData(data)) === data ? data : null
}

export function mascararData(texto: string) {
  const digitos = texto.replace(/\D/g, '').slice(0, 8)
  return [digitos.slice(0, 2), digitos.slice(2, 4), digitos.slice(4)].filter(Boolean).join('/')
}

export function editarCentavos(valor: number, anterior: string, digitado: string) {
  if (/^\d*$/.test(digitado)) return Number(digitado.slice(0, 13))
  const menor = Math.min(anterior.length, digitado.length)
  let inicio = 0
  while (inicio < menor && anterior[inicio] === digitado[inicio]) inicio++
  let fim = 0
  while (fim < menor - inicio && anterior.at(-1 - fim) === digitado.at(-1 - fim)) fim++
  const removidos = soDigitos(anterior.slice(inicio, anterior.length - fim))
  const inseridos = soDigitos(digitado.slice(inicio, digitado.length - fim))
  const apagar = removidos.length || (digitado.length < anterior.length ? 1 : 0)
  const mantidos = removidos === soDigitos(anterior) ? '' : String(valor).slice(0, -apagar || undefined)
  return Number((mantidos + inseridos).slice(0, 13))
}

export function hojeIso() {
  return iso(new Date())
}

export function deslocarDia(data: string, dias: number) {
  const nova = comoData(data)
  nova.setDate(nova.getDate() + dias)
  return iso(nova)
}

export function deslocarMes(mes: string, passos: number) {
  const nova = comoData(`${mes}-01`)
  nova.setMonth(nova.getMonth() + passos)
  return iso(nova).slice(0, 7)
}

export function limitesDoMes(mes: string) {
  return { de: `${mes}-01`, ate: deslocarDia(`${deslocarMes(mes, 1)}-01`, -1) }
}

function soDigitos(texto: string) {
  return texto.replace(/\D/g, '')
}

function comoData(data: string) {
  const [ano, mes, dia] = data.split('-').map(Number)
  return new Date(ano, mes - 1, dia)
}

function iso(data: Date) {
  return [data.getFullYear(), data.getMonth() + 1, data.getDate()].map((parte) => String(parte).padStart(2, '0')).join('-')
}
