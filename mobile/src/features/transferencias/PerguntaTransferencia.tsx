import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Modal, Pressable, ScrollView, StyleSheet, View } from 'react-native'
import { Botao } from '@/componentes/Botao'
import { Texto } from '@/componentes/Texto'
import { type Pergunta, proximaPergunta, responder } from '@/dados/perguntas'
import { useCadastros, useGravar } from '@/features/lancamentos/useDados'
import { formatarMoeda } from '@/lib/formatos'
import { useTema } from '@/lib/tema'
import { useAberta } from '@/sessao/Sessao'

export function PerguntaTransferencia() {
  const { banco } = useAberta()
  const { data: pergunta } = useQuery({ queryKey: ['pergunta'], queryFn: () => proximaPergunta(banco) })
  return pergunta ? <Janela key={pergunta.lancamento.id} pergunta={pergunta} /> : null
}

function Janela({ pergunta: { lancamento, sugestoes, mensagem } }: { pergunta: Pergunta }) {
  const { cores } = useTema()
  const { data: cadastros } = useCadastros()
  const [recusadas, setRecusadas] = useState<string[]>([])
  const conta = (id: string) => cadastros?.contas.find((candidata) => candidata.id === id)
  const moeda = conta(lancamento.contaId)?.moeda
  const escolhidas = sugestoes.filter(({ regraId }) => !recusadas.includes(regraId))
  const total = escolhidas.reduce((soma, { valorCentavos }) => soma + valorCentavos, 0)
  const agendada = lancamento.dataEfetiva === null
  const gravar = useGravar<string[]>((banco, regraIds) => responder(banco, lancamento.id, regraIds))
  const recusar = () => gravar.mutate([])
  const alternar = (id: string) => setRecusadas(recusadas.includes(id) ? recusadas.filter((recusada) => recusada !== id) : [...recusadas, id])

  return (
    <Modal visible transparent animationType="fade" onRequestClose={recusar}>
      <View style={estilos.fundo}>
        <View style={[estilos.caixa, { backgroundColor: cores.cartao, borderColor: cores.borda }]}>
          <Texto tamanho="titulo" forte accessibilityRole="header">
            Transferir parte desta entrada?
          </Texto>
          <Texto cor="textoSuave">
            {lancamento.descricao}, em {conta(lancamento.contaId)?.nome ?? 'sua conta'}.{' '}
            {agendada ? 'A transferência fica agendada para a mesma data.' : 'O sistema registra o lançamento; a transferência no banco é com você.'}
          </Texto>
          <ScrollView style={estilos.lista}>
            {sugestoes.map(({ regraId, nome, contaDestinoId, valorCentavos, jaAgendada }) => {
              const marcada = !recusadas.includes(regraId)
              const valor = formatarMoeda(valorCentavos, moeda)
              return (
                <Pressable
                  key={regraId}
                  accessibilityRole="checkbox"
                  accessibilityLabel={`${nome}, ${valor}`}
                  accessibilityState={{ checked: marcada }}
                  onPress={() => alternar(regraId)}
                  style={[estilos.opcao, { borderColor: cores.borda }]}
                >
                  <View style={[estilos.marca, { borderColor: cores.primaria, backgroundColor: marcada ? cores.primaria : 'transparent' }]}>
                    {marcada && (
                      <Texto tamanho="pequeno" forte cor="sobrePrimaria">
                        ✓
                      </Texto>
                    )}
                  </View>
                  <View style={estilos.cresce}>
                    <Texto forte numberOfLines={1}>
                      {nome}
                    </Texto>
                    <Texto tamanho="pequeno" cor="textoSuave">
                      Para {conta(contaDestinoId)?.nome ?? 'outra conta'}
                      {jaAgendada ? ' · já agendada' : ''}
                    </Texto>
                  </View>
                  <Texto forte>{valor}</Texto>
                </Pressable>
              )
            })}
          </ScrollView>
          {(mensagem ?? gravar.error) && <Texto cor="erro">{gravar.error?.message ?? mensagem}</Texto>}
          <Botao
            titulo={`${agendada ? 'Agendar' : 'Transferir'} ${formatarMoeda(total, moeda)}`}
            ocupado={gravar.isPending}
            desativado={escolhidas.length === 0}
            aoTocar={() => gravar.mutate(escolhidas.map(({ regraId }) => regraId))}
          />
          <Botao titulo="Agora não" variante="contorno" desativado={gravar.isPending} aoTocar={recusar} />
        </View>
      </View>
    </Modal>
  )
}

const estilos = StyleSheet.create({
  fundo: { flex: 1, justifyContent: 'center', padding: 16, backgroundColor: '#00000099' },
  caixa: { borderWidth: 1, borderRadius: 14, padding: 20, gap: 12, maxHeight: '90%' },
  lista: { flexGrow: 0 },
  opcao: { minHeight: 56, paddingVertical: 8, borderBottomWidth: StyleSheet.hairlineWidth, flexDirection: 'row', alignItems: 'center', gap: 12 },
  marca: { width: 24, height: 24, borderWidth: 2, borderRadius: 6, alignItems: 'center', justifyContent: 'center' },
  cresce: { flex: 1 },
})
