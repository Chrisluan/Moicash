import { z } from 'zod'
import { textoObrigatorio } from '@/features/autenticacao/esquemas'
import type { Dados, Recurso, Resumo } from '@/features/cadastros/recursos'

export type RecursoSimples = Exclude<Recurso, 'contas' | 'cartoes' | 'metas' | 'filtros' | 'transferencias' | 'cenarios' | 'ativos'>

export const esquemaCadastro = z.object({
  nome: textoObrigatorio('Informe o nome'),
  tipo: z.string(),
  paiId: z.string(),
  inicio: z.string(),
  fim: z.string(),
  documento: z.string().max(18, 'Use até 18 caracteres'),
  email: z.union([z.literal(''), z.email('Informe um e-mail válido')]),
  telefone: z.string().max(30, 'Use até 30 caracteres'),
  endereco: z.string().max(300, 'Use até 300 caracteres'),
  categoriaId: z.string(),
  centroId: z.string(),
  projetoId: z.string(),
  contatoId: z.string(),
  carneLeao: z.string(),
  arquivada: z.boolean(),
})

export type Formulario = z.infer<typeof esquemaCadastro>

type Definicao = {
  titulo: string
  singular: string
  vazio: string
  tipos: { valor: string; rotulo: string }[]
  campos: (keyof Formulario)[]
}

export const definicoes: Record<RecursoSimples, Definicao> = {
  categorias: {
    titulo: 'Categorias',
    singular: 'categoria',
    vazio: 'Agrupe receitas e despesas para entender para onde vai o dinheiro.',
    tipos: [
      { valor: 'despesa', rotulo: 'Despesa' },
      { valor: 'receita', rotulo: 'Receita' },
    ],
    campos: ['tipo', 'paiId', 'carneLeao'],
  },
  centros: {
    titulo: 'Centros',
    singular: 'centro',
    vazio: 'Separe resultados por área, filial ou pessoa.',
    tipos: [
      { valor: 'custo', rotulo: 'Custo' },
      { valor: 'lucro', rotulo: 'Lucro' },
    ],
    campos: ['tipo'],
  },
  projetos: {
    titulo: 'Projetos',
    singular: 'projeto',
    vazio: 'Acompanhe obras, viagens e outros planos com começo e fim.',
    tipos: [],
    campos: ['inicio', 'fim'],
  },
  contatos: {
    titulo: 'Contatos',
    singular: 'contato',
    vazio: 'Cadastre quem paga e quem recebe.',
    tipos: [
      { valor: 'fornecedor', rotulo: 'Fornecedor' },
      { valor: 'cliente', rotulo: 'Cliente' },
      { valor: 'ambos', rotulo: 'Cliente e fornecedor' },
    ],
    campos: ['tipo', 'documento', 'email', 'telefone', 'endereco'],
  },
  tags: {
    titulo: 'Tags',
    singular: 'tag',
    vazio: 'Marque lançamentos com palavras livres.',
    tipos: [],
    campos: [],
  },
  regras: {
    titulo: 'Regras',
    singular: 'regra',
    vazio: 'Ao importar, o lançamento cuja descrição tiver o texto da regra já vem com a classificação escolhida.',
    tipos: [],
    campos: ['categoriaId', 'centroId', 'projetoId', 'contatoId'],
  },
}

export function opcoesCarneLeao(tipo: string) {
  return tipo === 'receita'
    ? [{ valor: 'rendimento', rotulo: 'Rendimento de pessoa física ou do exterior' }]
    : [
        { valor: 'livroCaixa', rotulo: 'Livro-caixa' },
        { valor: 'previdencia', rotulo: 'Previdência oficial (INSS)' },
        { valor: 'pensao', rotulo: 'Pensão alimentícia judicial ou por escritura' },
      ]
}

export function valoresIniciais(recurso: RecursoSimples, atual?: Resumo<RecursoSimples>): Formulario {
  const dados: Record<string, unknown> = { ...atual }
  const texto = (campo: string) => (dados[campo] as string | null | undefined) ?? ''
  return {
    nome: texto('nome'),
    tipo: texto('tipo') || (definicoes[recurso].tipos[0]?.valor ?? ''),
    paiId: texto('paiId'),
    inicio: texto('inicio'),
    fim: texto('fim'),
    documento: texto('documento'),
    email: texto('email'),
    telefone: texto('telefone'),
    endereco: texto('endereco'),
    categoriaId: texto('categoriaId'),
    centroId: texto('centroId'),
    projetoId: texto('projetoId'),
    contatoId: texto('contatoId'),
    carneLeao: texto('carneLeao'),
    arquivada: atual?.arquivada ?? false,
  }
}

export function comoDados(recurso: RecursoSimples, formulario: Formulario) {
  const campos = definicoes[recurso].campos.map((campo) => [campo, formulario[campo] || null])
  return { nome: formulario.nome, arquivada: formulario.arquivada, ...Object.fromEntries(campos) } as Dados<RecursoSimples>
}
