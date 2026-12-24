import { useState } from 'react'
import { StyleSheet, Switch, View } from 'react-native'
import { Botao } from '@/componentes/Botao'
import { Campo } from '@/componentes/Campo'
import { CampoValor } from '@/componentes/CampoValor'
import { Confirmacao } from '@/componentes/Confirmacao'
import { Segmentos } from '@/componentes/Segmentos'
import { type Opcao, Seletor } from '@/componentes/Seletor'
import { Texto } from '@/componentes/Texto'
import type { Arquivo } from '@/dados/anexos'
import { excluirLancamento, type Lancamento, salvarLancamento } from '@/dados/lancamentos'
import { AnexosDoLancamento, AnexosNovos } from '@/features/anexos/CampoAnexos'
import { dadosDe, opcoesRepetir, opcoesTipo, type Tipo, validar, type Valores, valoresDe } from '@/features/lancamentos/formulario'
import { type useCadastros, useGravar } from '@/features/lancamentos/useDados'
import type { Esquemas } from '@/lib/api'
import { formatarMoeda, mascararData } from '@/lib/formatos'

type Cadastros = NonNullable<ReturnType<typeof useCadastros>['data']>
type Propriedades = { lancamento?: Lancamento; cadastros: Cadastros; aoTerminar: () => void }

export function FormularioLancamento({ lancamento, cadastros, aoTerminar }: Propriedades) {
  const { contas, categorias, contatos } = cadastros
  const ativas = contas.filter((conta) => !conta.arquivada)
  const [valores, setValores] = useState(() => valoresDe(lancamento, (ativas.find((conta) => conta.tipo === 'corrente') ?? ativas[0])?.id ?? ''))
  const [tentou, setTentou] = useState(false)
  const [excluindo, setExcluindo] = useState(false)
  const [arquivos, setArquivos] = useState<Arquivo[]>([])
  const salvar = useGravar<Valores>((banco, dados) => salvarLancamento(banco, dadosDe(dados, lancamento), lancamento, arquivos), aoTerminar)
  const excluir = useGravar((banco) => excluirLancamento(banco, lancamento!.id), aoTerminar)

  const mudar = (mudancas: Partial<Valores>) => setValores((atuais) => ({ ...atuais, ...mudancas }))
  const moedaDe = (id: string) => contas.find((conta) => conta.id === id)?.moeda
  const transferencia = valores.tipo === 'transferencia'
  const completos = {
    ...valores,
    moedasDiferentes: transferencia && Boolean(valores.contaDestinoId) && moedaDe(valores.contaDestinoId) !== moedaDe(valores.contaId),
  }
  const erros = tentou ? validar(completos) : {}
  const falha = salvar.error ?? excluir.error

  return (
    <>
      {!valores.dividido && (
        <Segmentos rotulo="Tipo" valor={valores.tipo} opcoes={opcoesTipo} aoMudar={(tipo) => mudar({ tipo: tipo as Tipo, categoriaId: '' })} />
      )}
      {valores.dividido ? (
        <Texto cor="textoSuave">
          {formatarMoeda(valores.valor, moedaDe(valores.contaId))} divididos em {lancamento!.itens.length} itens. Para mudar a divisão, use o
          site.
        </Texto>
      ) : (
        <CampoValor
          rotulo="Valor"
          destaque
          valor={valores.valor}
          moeda={moedaDe(valores.contaId)}
          aoMudar={(valor) => mudar({ valor })}
          erro={erros.valor}
        />
      )}
      <Campo rotulo="Descrição" value={valores.descricao} onChangeText={(descricao) => mudar({ descricao })} maxLength={200} erro={erros.descricao} />
      <Seletor
        rotulo={transferencia ? 'Sai de' : 'Conta'}
        valor={valores.contaId}
        opcoes={opcoesDe(contas, valores.contaId)}
        aoMudar={(contaId) => mudar({ contaId })}
        erro={erros.contaId}
      />
      {transferencia && (
        <Seletor
          rotulo="Vai para"
          valor={valores.contaDestinoId}
          opcoes={opcoesDe(contas, valores.contaDestinoId)}
          aoMudar={(contaDestinoId) => mudar({ contaDestinoId })}
          erro={erros.contaDestinoId}
        />
      )}
      {completos.moedasDiferentes && (
        <CampoValor
          rotulo="Valor que chega"
          valor={valores.valorDestino}
          moeda={moedaDe(valores.contaDestinoId)}
          aoMudar={(valorDestino) => mudar({ valorDestino })}
          erro={erros.valorDestino}
        />
      )}
      {!transferencia && !valores.dividido && (
        <Seletor
          rotulo="Categoria"
          valor={valores.categoriaId}
          opcoes={opcoesCategoria(categorias, valores.tipo, valores.categoriaId)}
          aoMudar={(categoriaId) => mudar({ categoriaId })}
          vazio="Sem categoria"
        />
      )}
      <CampoData rotulo="Data prevista" valor={valores.dataPrevista} aoMudar={(dataPrevista) => mudar({ dataPrevista })} erro={erros.dataPrevista} />
      <View style={estilos.linha}>
        <Texto style={estilos.cresce}>{valores.tipo === 'receita' ? 'Já recebi' : transferencia ? 'Já transferi' : 'Já paguei'}</Texto>
        <Switch accessibilityLabel="Confirmado" value={valores.confirmado} onValueChange={(confirmado) => mudar({ confirmado })} />
      </View>
      {valores.confirmado && (
        <CampoData rotulo="Data efetiva" valor={valores.dataEfetiva} aoMudar={(dataEfetiva) => mudar({ dataEfetiva })} erro={erros.dataEfetiva} />
      )}
      {!lancamento && (
        <Seletor
          rotulo="Repetir"
          valor={valores.repetir}
          opcoes={opcoesRepetir}
          aoMudar={(repetir) => mudar({ repetir: repetir as Valores['repetir'] })}
          ajuda={valores.repetir === 'nao' ? undefined : 'As próximas aparecem depois de sincronizar.'}
        />
      )}
      {valores.repetir === 'parcelada' && (
        <Campo
          rotulo="Parcelas"
          inputMode="numeric"
          maxLength={3}
          value={valores.parcelas}
          onChangeText={(parcelas) => mudar({ parcelas: parcelas.replace(/\D/g, '') })}
          ajuda="O valor informado é o total e será dividido."
          erro={erros.parcelas}
        />
      )}
      <Seletor
        rotulo="Contato"
        valor={valores.contatoId}
        opcoes={opcoesDe(contatos, valores.contatoId)}
        aoMudar={(contatoId) => mudar({ contatoId })}
        vazio="Sem contato"
      />
      <Campo
        rotulo="Observação"
        multiline
        value={valores.observacao}
        onChangeText={(observacao) => mudar({ observacao })}
        maxLength={2000}
        erro={erros.observacao}
      />
      {lancamento ? <AnexosDoLancamento lancamento={lancamento} /> : <AnexosNovos arquivos={arquivos} aoMudar={setArquivos} />}
      {falha && (
        <Texto cor="erro" accessibilityRole="alert">
          {falha.message}
        </Texto>
      )}
      {tentou && Object.keys(erros).length > 0 && <Texto cor="erro">Confira os campos marcados.</Texto>}
      <Botao
        titulo="Salvar"
        ocupado={salvar.isPending}
        aoTocar={() => {
          setTentou(true)
          if (Object.keys(validar(completos)).length === 0) salvar.mutate(completos)
        }}
      />
      {lancamento && <Botao titulo="Excluir" variante="perigo" ocupado={excluir.isPending} aoTocar={() => setExcluindo(true)} />}
      <Confirmacao
        aberta={excluindo}
        titulo="Excluir lançamento?"
        descricao={lancamento?.serie ? 'Só este será excluído. Os outros da repetição continuam.' : 'Ele deixa de contar nos saldos.'}
        confirmar="Excluir"
        aoCancelar={() => setExcluindo(false)}
        aoConfirmar={() => {
          setExcluindo(false)
          excluir.mutate()
        }}
      />
    </>
  )
}

type PropriedadesData = { rotulo: string; valor: string; aoMudar: (valor: string) => void; erro?: string }

function CampoData({ rotulo, valor, aoMudar, erro }: PropriedadesData) {
  return (
    <Campo
      rotulo={rotulo}
      inputMode="numeric"
      placeholder="dd/mm/aaaa"
      maxLength={10}
      value={valor}
      onChangeText={(texto) => aoMudar(mascararData(texto))}
      erro={erro}
    />
  )
}

function opcoesDe(cadastros: { id: string; nome: string; arquivada: boolean }[], atual: string): Opcao[] {
  return cadastros.filter((c) => !c.arquivada || c.id === atual).map((c) => ({ valor: c.id, rotulo: c.nome }))
}

function opcoesCategoria(categorias: Esquemas['CategoriaResumo'][], tipo: Tipo, atual: string): Opcao[] {
  const nomes = new Map(categorias.map((categoria) => [categoria.id, categoria.nome]))
  return categorias
    .filter((categoria) => categoria.tipo === tipo && (!categoria.arquivada || categoria.id === atual))
    .map(({ id, nome, paiId }) => ({ valor: id, rotulo: paiId ? `${nomes.get(paiId) ?? ''} › ${nome}` : nome }))
    .sort((a, b) => a.rotulo.localeCompare(b.rotulo, 'pt-BR'))
}

const estilos = StyleSheet.create({
  linha: { flexDirection: 'row', alignItems: 'center', minHeight: 48 },
  cresce: { flex: 1 },
})
