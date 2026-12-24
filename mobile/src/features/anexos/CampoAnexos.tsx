import { useMutation, useQuery } from '@tanstack/react-query'
import { Pressable, StyleSheet, View } from 'react-native'
import { Botao } from '@/componentes/Botao'
import { Moldura } from '@/componentes/Campo'
import { Texto } from '@/componentes/Texto'
import { anexar, type Arquivo, lerConteudo, listarAnexos, MAXIMO_POR_LANCAMENTO, removerAnexo } from '@/dados/anexos'
import type { Lancamento } from '@/dados/lancamentos'
import { abrirArquivo, escolher, fotografar } from '@/features/anexos/arquivos'
import { useGravar } from '@/features/lancamentos/useDados'
import { useTema } from '@/lib/tema'
import { useAberta } from '@/sessao/Sessao'

export function AnexosNovos({ arquivos, aoMudar }: { arquivos: Arquivo[]; aoMudar: (arquivos: Arquivo[]) => void }) {
  return (
    <Moldura rotulo="Anexos">
      {arquivos.map((arquivo, indice) => (
        <Item
          key={`${indice}-${arquivo.nome}`}
          nome={arquivo.nome}
          detalhe="Sobe depois de salvar"
          aoRemover={() => aoMudar(arquivos.filter((outro) => outro !== arquivo))}
        />
      ))}
      <Adicionar cheio={arquivos.length >= MAXIMO_POR_LANCAMENTO} aoEscolher={(arquivo) => aoMudar([...arquivos, arquivo])} />
    </Moldura>
  )
}

export function AnexosDoLancamento({ lancamento }: { lancamento: Lancamento }) {
  const { banco, pedir } = useAberta()
  const { data: locais = [] } = useQuery({ queryKey: ['anexos', lancamento.id], queryFn: () => listarAnexos(banco, lancamento.id) })
  const guardar = useGravar<Arquivo>((destino, arquivo) => anexar(destino, lancamento.id, arquivo))
  const remover = useGravar<string>(removerAnexo)
  const abrir = useMutation({
    mutationFn: async ({ id, nome, tipo, local }: { id: string; nome: string; tipo: string; local: boolean }) => {
      const conteudo = local ? await lerConteudo(banco, id) : await pedir<Uint8Array>('GET', `/api/anexos/${id}`, undefined, 'bytes')
      if (conteudo) await abrirArquivo({ nome, tipo, conteudo })
    },
  })
  const enviados = new Set(lancamento.anexos.map(({ id }) => id))
  const falha = guardar.error ?? remover.error ?? abrir.error
  return (
    <Moldura rotulo="Anexos" erro={falha?.message}>
      {lancamento.anexos.map(({ id, nome, tipoConteudo }) => (
        <Item key={id} nome={nome} detalhe="Enviado" aoAbrir={() => abrir.mutate({ id, nome, tipo: tipoConteudo, local: false })} />
      ))}
      {locais
        .filter(({ id }) => !enviados.has(id))
        .map(({ id, nome, tipo, estado, mensagem }) => (
          <Item
            key={id}
            nome={nome}
            detalhe={estado === 'erro' ? `Recusado: ${mensagem}` : 'Para enviar'}
            erro={estado === 'erro'}
            aoAbrir={() => abrir.mutate({ id, nome, tipo, local: true })}
            aoRemover={() => remover.mutate(id)}
          />
        ))}
      <Adicionar cheio={lancamento.anexos.length + locais.length >= MAXIMO_POR_LANCAMENTO} aoEscolher={guardar.mutate} />
    </Moldura>
  )
}

function Adicionar({ cheio, aoEscolher }: { cheio: boolean; aoEscolher: (arquivo: Arquivo) => void }) {
  const buscar = useMutation({
    mutationFn: (origem: () => Promise<Arquivo | null>) => origem(),
    onSuccess: (arquivo) => arquivo && aoEscolher(arquivo),
  })
  if (cheio) {
    return (
      <Texto tamanho="pequeno" cor="textoSuave">
        Cada lançamento aceita até {MAXIMO_POR_LANCAMENTO} anexos.
      </Texto>
    )
  }
  return (
    <>
      <View style={estilos.linha}>
        <View style={estilos.cresce}>
          <Botao titulo="Tirar foto" variante="contorno" ocupado={buscar.isPending} aoTocar={() => buscar.mutate(fotografar)} />
        </View>
        <View style={estilos.cresce}>
          <Botao titulo="Escolher" rotulo="Escolher arquivo" variante="contorno" ocupado={buscar.isPending} aoTocar={() => buscar.mutate(escolher)} />
        </View>
      </View>
      {buscar.error && (
        <Texto tamanho="pequeno" cor="erro" accessibilityRole="alert">
          {buscar.error.message}
        </Texto>
      )}
    </>
  )
}

type PropriedadesItem = { nome: string; detalhe: string; erro?: boolean; aoAbrir?: () => void; aoRemover?: () => void }

export function Item({ nome, detalhe, erro = false, aoAbrir, aoRemover }: PropriedadesItem) {
  const { cores } = useTema()
  return (
    <View style={[estilos.item, { borderColor: cores.borda, backgroundColor: cores.cartao }]}>
      <Pressable
        accessibilityRole={aoAbrir ? 'button' : 'text'}
        accessibilityLabel={`${aoAbrir ? 'Abrir ' : ''}${nome}, ${detalhe}`}
        disabled={!aoAbrir}
        onPress={aoAbrir}
        style={estilos.corpo}
      >
        <Texto numberOfLines={1}>{nome}</Texto>
        <Texto tamanho="pequeno" cor={erro ? 'erro' : 'textoSuave'}>
          {detalhe}
        </Texto>
      </Pressable>
      {aoRemover && (
        <Pressable accessibilityRole="button" accessibilityLabel={`Remover ${nome}`} onPress={aoRemover} style={estilos.remover}>
          <Texto cor="erro">✕</Texto>
        </Pressable>
      )}
    </View>
  )
}

const estilos = StyleSheet.create({
  linha: { flexDirection: 'row', gap: 8 },
  cresce: { flex: 1 },
  item: { borderWidth: 1, borderRadius: 10, flexDirection: 'row', alignItems: 'stretch' },
  corpo: { flex: 1, minHeight: 52, paddingHorizontal: 12, paddingVertical: 8, justifyContent: 'center' },
  remover: { width: 48, alignItems: 'center', justifyContent: 'center' },
})
