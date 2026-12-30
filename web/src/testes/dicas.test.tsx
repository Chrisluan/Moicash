import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test } from 'vitest'
import { abrir, enviadas, prepararServidor, responder } from '@/testes/apoio'

prepararServidor()

test('cadastra a chave e mostra as dicas', async () => {
  responder('GET /api/ia', { corpo: { configurada: false } }, { corpo: { configurada: true } })
  responder('PUT /api/ia/chave', {})
  responder('POST /api/ia/dicas', { corpo: { momento: [{ titulo: 'Guarde a sobra', texto: 'Em fevereiro.' }], gerais: [] } })
  abrir('/dicas')

  await userEvent.type(await screen.findByLabelText('Chave do Google AI'), 'chave-de-teste-0123456789')
  await userEvent.click(screen.getByRole('button', { name: 'Guardar chave' }))
  await userEvent.click(await screen.findByRole('button', { name: 'Gerar dicas' }))

  expect(await screen.findByText('Guarde a sobra')).toBeInTheDocument()
  expect(enviadas.find(({ rota }) => rota === 'PUT /api/ia/chave')?.corpo).toEqual({ chave: 'chave-de-teste-0123456789' })
})
