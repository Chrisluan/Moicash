import { z } from 'zod'

export const email = z.email('Informe um e-mail válido').max(254)
export const senhaNova = z.string().min(10, 'Use pelo menos 10 caracteres').max(128, 'Use até 128 caracteres')
export const textoObrigatorio = (mensagem: string) => z.string().trim().min(1, mensagem).max(120, 'Use até 120 caracteres')
