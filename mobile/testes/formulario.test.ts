import { expect, test } from 'vitest'
import type { Lancamento } from '@/dados/lancamentos'
import { dadosDe, validar, valoresDe } from '@/features/lancamentos/formulario'
import { deslocarMes, editarCentavos, formatarMoeda, lerData, limitesDoMes, mascararData } from '@/lib/formatos'

const base = { ...valoresDe(undefined, 'conta'), descricao: ' Feira ', valor: 1_234, dataPrevista: '10/12/2026', dataEfetiva: '11/12/2026' }

const item = (valorCentavos: number) => ({
  tipo: 'despesa' as const,
  valorCentavos,
  categoriaId: 'casa',
  centroId: 'obra',
  projetoId: null,
  contaDestinoId: null,
  valorDestinoCentavos: null,
  conciliadoDestino: false,
})

const lancamento = (itens: Lancamento['itens']) =>
  ({
    id: 'a',
    rev: 1,
    contaId: 'conta',
    valorCentavos: itens.reduce((soma, i) => soma + i.valorCentavos, 0),
    dataPrevista: '2026-12-10',
    dataEfetiva: null,
    dataCompetencia: '2026-11-01',
    descricao: 'Compra',
    contatoId: null,
    formaPagamento: 'pix',
    observacao: null,
    tagIds: ['t'],
    fatura: { id: 'f', cartaoId: 'conta', competencia: '2027-01-01', escolhida: true, fechada: false },
    itens,
  }) as unknown as Lancamento

test('despesa sai negativa e receita positiva', () => {
  expect(validar(base)).toEqual({})
  expect(dadosDe(base)).toMatchObject({ descricao: 'Feira', dataPrevista: '2026-12-10', dataEfetiva: null, itens: [{ valorCentavos: -1_234 }] })
  expect(dadosDe({ ...base, tipo: 'receita', confirmado: true })).toMatchObject({ dataEfetiva: '2026-12-11', itens: [{ valorCentavos: 1_234 }] })
})

test('aponta o que falta', () => {
  expect(validar({ ...base, valor: 0, descricao: '', contaId: '', dataPrevista: '31/02/2026' })).toEqual({
    valor: expect.any(String),
    descricao: expect.any(String),
    contaId: expect.any(String),
    dataPrevista: expect.any(String),
  })
  expect(validar({ ...base, tipo: 'transferencia', contaDestinoId: 'conta' })).toHaveProperty('contaDestinoId')
  expect(validar({ ...base, tipo: 'transferencia', contaDestinoId: 'outra', moedasDiferentes: true })).toHaveProperty('valorDestino')
  expect(validar({ ...base, repetir: 'parcelada', parcelas: '1' })).toHaveProperty('parcelas')
})

test('editar preserva o que o aplicativo não mostra', () => {
  const simples = lancamento([item(-500)])
  expect(dadosDe({ ...valoresDe(simples, ''), descricao: 'Nova' }, simples)).toMatchObject({
    descricao: 'Nova',
    dataCompetencia: '2026-11-01',
    formaPagamento: 'pix',
    tagIds: ['t'],
    fatura: '2027-01-01',
    itens: [{ valorCentavos: -500, categoriaId: 'casa', centroId: 'obra' }],
  })
  const dividido = lancamento([item(-300), item(-200)])
  expect(validar(valoresDe(dividido, ''))).toEqual({})
  expect(dadosDe(valoresDe(dividido, ''), dividido).itens.map((i) => i.valorCentavos)).toEqual([-300, -200])
})

test('valor não depende da posição do cursor', () => {
  for (const recuo of [0, 1, 2, 3, 4]) {
    let valor = 0
    for (const digito of '1234') {
      const texto = formatarMoeda(valor)
      const corte = texto.length - recuo
      valor = editarCentavos(valor, texto, texto.slice(0, corte) + digito + texto.slice(corte))
    }
    expect(valor).toBe(1_234)
  }
  const texto = formatarMoeda(123_456)
  for (let i = 3; i < texto.length; i++) {
    expect(editarCentavos(123_456, texto, texto.slice(0, i) + texto.slice(i + 1))).toBe(12_345)
  }
  expect(editarCentavos(123_456, texto, '')).toBe(0)
  expect(editarCentavos(123_456, texto, '7')).toBe(7)
  expect(editarCentavos(123_456, texto, '6')).toBe(6)
  expect(editarCentavos(5, formatarMoeda(5), formatarMoeda(5).slice(0, -1))).toBe(0)
})

test('datas e meses', () => {
  expect(mascararData('10122026')).toBe('10/12/2026')
  expect(lerData('29/02/2027')).toBeNull()
  expect(deslocarMes('2026-12', 1)).toBe('2027-01')
  expect(limitesDoMes('2028-02')).toEqual({ de: '2028-02-01', ate: '2028-02-29' })
})
