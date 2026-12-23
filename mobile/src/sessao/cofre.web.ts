const memoria = new Map<string, string>()

export const cofre = {
  ler: async (nome: string) => memoria.get(nome) ?? null,
  gravar: async (nome: string, valor: string) => void memoria.set(nome, valor),
  apagar: async (nome: string) => void memoria.delete(nome),
}
