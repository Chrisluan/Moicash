import { Pressable, StyleSheet, View } from 'react-native'
import { Texto } from '@/componentes/Texto'
import type { Lancamento, Linha, Situacao } from '@/dados/lancamentos'
import type { useCadastros } from '@/features/lancamentos/useDados'
import { formatarComSinal, formatarMoeda, hojeIso } from '@/lib/formatos'
import { type Cores, useTema } from '@/lib/tema'

type Cadastros = ReturnType<typeof useCadastros>['data']
type Propriedades = { linha: Linha; cadastros: Cadastros; aoAbrir: () => void; aoConfirmar?: () => void }

const situacoes: Record<Situacao, { rotulo: string; cor: keyof Cores }> = {
  sincronizado: { rotulo: 'Sincronizado', cor: 'textoSuave' },
  pendente: { rotulo: 'Para enviar', cor: 'alerta' },
  conflito: { rotulo: 'Conflito', cor: 'erro' },
  erro: { rotulo: 'Recusado', cor: 'erro' },
}

export function descreverValor(lancamento: Lancamento, moeda: string | undefined) {
  if (lancamento.itens[0]?.tipo === 'transferencia') {
    return { texto: formatarMoeda(Math.abs(lancamento.valorCentavos), moeda), cor: 'texto' as const }
  }
  return {
    texto: formatarComSinal(lancamento.valorCentavos, moeda),
    cor: lancamento.valorCentavos > 0 ? ('receita' as const) : ('texto' as const),
  }
}

export function CartaoLancamento({ linha, cadastros, aoAbrir, aoConfirmar }: Propriedades) {
  const { cores } = useTema()
  const { lancamento, situacao } = linha
  const conta = cadastros?.contas.find((c) => c.id === lancamento.contaId)
  const valor = descreverValor(lancamento, conta?.moeda)
  const andamento = descreverAndamento(lancamento)
  const detalhe = descreverDetalhe(lancamento, cadastros)
  const { rotulo, cor } = situacoes[situacao]
  return (
    <View style={[estilos.cartao, { borderColor: cores.borda, backgroundColor: cores.cartao }]}>
      <Pressable
        accessibilityRole="button"
        accessibilityLabel={`${lancamento.descricao}, ${valor.texto}, ${andamento}, ${rotulo}`}
        onPress={aoAbrir}
        style={estilos.corpo}
      >
        <View style={estilos.textos}>
          <Texto forte numberOfLines={1}>
            {lancamento.descricao}
          </Texto>
          <Texto tamanho="pequeno" cor="textoSuave" numberOfLines={1}>
            {detalhe}
          </Texto>
          {situacao !== 'sincronizado' && (
            <Texto tamanho="pequeno" cor={cor} forte>
              {linha.excluido ? `Exclusão: ${rotulo.toLowerCase()}` : rotulo}
            </Texto>
          )}
        </View>
        <View style={estilos.valor}>
          <Texto forte cor={valor.cor}>
            {valor.texto}
          </Texto>
          <Texto tamanho="pequeno" cor={andamento === 'Atrasado' ? 'erro' : 'textoSuave'}>
            {andamento}
          </Texto>
        </View>
      </Pressable>
      {aoConfirmar && !lancamento.dataEfetiva && situacao !== 'conflito' && (
        <Pressable
          accessibilityRole="button"
          accessibilityLabel={`Confirmar ${lancamento.descricao}`}
          onPress={aoConfirmar}
          style={[estilos.confirmar, { borderColor: cores.borda }]}
        >
          <Texto forte>✓</Texto>
        </Pressable>
      )}
    </View>
  )
}

function descreverAndamento({ dataEfetiva, dataPrevista, status }: Lancamento) {
  if (status === 'conciliado') return 'Conciliado'
  if (dataEfetiva) return 'Confirmado'
  return dataPrevista < hojeIso() ? 'Atrasado' : 'Agendado'
}

function descreverDetalhe({ itens, contaId, serie }: Lancamento, cadastros: Cadastros) {
  const nomeConta = (id: string | null) => cadastros?.contas.find((c) => c.id === id)?.nome ?? 'Conta'
  const parcela = serie?.parcelas ? ` · ${serie.seq}/${serie.parcelas}` : ''
  if (itens[0]?.tipo === 'transferencia') return `${nomeConta(contaId)} → ${nomeConta(itens[0].contaDestinoId)}${parcela}`
  const categoria =
    itens.length > 1 ? `${itens.length} categorias` : (cadastros?.categorias.find((c) => c.id === itens[0]?.categoriaId)?.nome ?? 'Sem categoria')
  return `${nomeConta(contaId)} · ${categoria}${parcela}`
}

const estilos = StyleSheet.create({
  cartao: { flexDirection: 'row', borderWidth: 1, borderRadius: 12, marginBottom: 8, overflow: 'hidden' },
  corpo: { flex: 1, flexDirection: 'row', gap: 12, padding: 12, alignItems: 'center' },
  textos: { flex: 1, gap: 2 },
  valor: { alignItems: 'flex-end', gap: 2 },
  confirmar: { width: 52, borderLeftWidth: 1, alignItems: 'center', justifyContent: 'center' },
})
