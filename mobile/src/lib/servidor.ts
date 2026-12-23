export function normalizarServidor(texto: string) {
  const limpo = texto.trim().replace(/\/+$/, '')
  const completo = /^https?:\/\//i.test(limpo) ? limpo : `https://${limpo}`
  const partes = /^(https?):\/\/([a-z0-9.-]+)(:\d+)?$/i.exec(completo)
  if (!limpo || !partes) return null
  const local = ['localhost', '127.0.0.1'].includes(partes[2])
  return partes[1].toLowerCase() === 'https' || local ? completo : null
}
