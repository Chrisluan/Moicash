import { StyleSheet, View } from 'react-native'
import { Botao } from '@/componentes/Botao'
import { Texto } from '@/componentes/Texto'
import { descartar, manterMinha } from '@/dados/fila'
import type { Lancamento, Linha } from '@/dados/lancamentos'
import { descreverValor } from '@/features/lancamentos/CartaoLancamento'
import { type useCadastros, useGravar } from '@/features/lancamentos/useDados'
import { formatarData } from '@/lib/formatos'
import { useTema } from '@/lib/tema'

type Cadastros = ReturnType<typeof useCadastros>['data']

export function EscolherVersao({ linha, cadastros, aoTerminar }: { linha: Linha; cadastros: Cadastros; aoTerminar?: () => void }) {
  const { lancamento, servidor, excluido, situacao, mensagem } = linha
  const minha = useGravar((banco) => manterMinha(banco, 'lancamento', lancamento.id), aoTerminar)
  const deles = useGravar((banco) => descartar(banco, 'lancamento', lancamento.id), aoTerminar)
  const falha = minha.error ?? deles.error
  const conflito = situacao === 'conflito'
  return (
    <View style={estilos.grupo}>
      <Texto cor="erro" forte>
        {conflito ? 'Este lançamento também mudou em outro lugar. Escolha qual versão fica.' : `Recusado: ${mensagem ?? 'sem motivo informado'}`}
      </Texto>
      <Versao titulo="Neste aparelho" lancamento={excluido ? null : lancamento} cadastros={cadastros} />
      {(conflito || servidor) && <Versao titulo="No servidor" lancamento={servidor} cadastros={cadastros} />}
      {falha && <Texto cor="erro">{falha.message}</Texto>}
      {conflito && <Botao titulo="Ficar com a deste aparelho" ocupado={minha.isPending} aoTocar={() => minha.mutate()} />}
      <Botao
        titulo={conflito ? 'Ficar com a do servidor' : servidor ? 'Desfazer minha mudança' : 'Descartar'}
        variante={conflito ? 'contorno' : 'perigo'}
        ocupado={deles.isPending}
        aoTocar={() => deles.mutate()}
      />
    </View>
  )
}

function Versao({ titulo, lancamento, cadastros }: { titulo: string; lancamento: Lancamento | null; cadastros: Cadastros }) {
  const { cores } = useTema()
  const nome = (lista: { id: string; nome: string }[] | undefined, id: string | null | undefined) => lista?.find((c) => c.id === id)?.nome
  const conta = cadastros?.contas.find((c) => c.id === lancamento?.contaId)
  return (
    <View style={[estilos.versao, { borderColor: cores.borda }]}>
      <Texto tamanho="pequeno" cor="textoSuave">
        {titulo}
      </Texto>
      {lancamento ? (
        <>
          <Texto forte>{lancamento.descricao}</Texto>
          <Texto>{descreverValor(lancamento, conta?.moeda).texto}</Texto>
          <Texto tamanho="pequeno" cor="textoSuave">
            {[
              conta?.nome,
              nome(cadastros?.categorias, lancamento.itens[0]?.categoriaId),
              nome(cadastros?.contatos, lancamento.contatoId),
              lancamento.dataEfetiva ? `confirmado em ${formatarData(lancamento.dataEfetiva)}` : `previsto para ${formatarData(lancamento.dataPrevista)}`,
            ]
              .filter(Boolean)
              .join(' · ')}
          </Texto>
          {lancamento.observacao && <Texto tamanho="pequeno">{lancamento.observacao}</Texto>}
        </>
      ) : (
        <Texto forte>Excluído</Texto>
      )}
    </View>
  )
}

const estilos = StyleSheet.create({ grupo: { gap: 12 }, versao: { borderWidth: 1, borderRadius: 12, padding: 12, gap: 4 } })
