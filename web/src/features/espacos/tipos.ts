import { z } from 'zod'

export const tipoEspaco = z.enum(['pessoal', 'empresarial'])

export const opcoesTipo = [
  { valor: 'pessoal', rotulo: 'Pessoal' },
  { valor: 'empresarial', rotulo: 'Empresarial' },
]
