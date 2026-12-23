import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { type Control, Controller, useFieldArray, useForm, useWatch } from 'react-hook-form'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Field, FieldError, FieldGroup, FieldLabel, FieldLegend, FieldSet } from '@/components/ui/field'
import { Textarea } from '@/components/ui/textarea'
import { CampoLigado } from '@/componentes/CampoLigado'
import { CampoOpcoes } from '@/componentes/CampoOpcoes'
import { CampoTexto } from '@/componentes/CampoTexto'
import { CampoValor } from '@/componentes/CampoValor'
import { AvisoErro } from '@/componentes/Estados'
import { Seletor } from '@/componentes/Seletor'
import { opcoesCategoria, opcoesDe } from '@/features/cadastros/opcoes'
import { type Resumo, useCadastro } from '@/features/cadastros/recursos'
import {
  comoDados,
  esquemaLancamento,
  type FormularioLancamento as Formulario,
  itemVazio,
  opcoesFatura,
  valoresDe,
} from '@/features/lancamentos/formulario'
import {
  opcoesEscopo,
  opcoesFimDeSemana,
  opcoesForma,
  opcoesFrequencia,
  opcoesRepetir,
  opcoesTipo,
  opcoesTipoItem,
} from '@/features/lancamentos/rotulos'
import { type Lancamento, useSalvarLancamento } from '@/features/lancamentos/useLancamentos'

type Propriedades = {
  contas: Resumo<'contas'>[]
  lancamento?: Lancamento
  clonar?: boolean
  aoSalvar: () => void
}

type ComControle = { controle: Control<Formulario> }

export function FormularioLancamento({ contas, lancamento, clonar = false, aoSalvar }: Propriedades) {
  const contaPadrao = contas.find(({ arquivada }) => !arquivada)?.id ?? ''
  const { control, handleSubmit, setValue, getValues } = useForm<Formulario>({
    resolver: zodResolver(esquemaLancamento),
    defaultValues: valoresDe(lancamento, clonar, contaPadrao),
  })
  const [maisOpcoes, setMaisOpcoes] = useState(false)
  const [transferencia, itens, contaId, contaDestinoId, confirmado, dataPrevista, fatura, repetir, escopo] = useWatch({
    control,
    name: ['transferencia', 'itens', 'contaId', 'contaDestinoId', 'confirmado', 'dataPrevista', 'fatura', 'repetir', 'escopo'],
  })
  const atual = clonar ? undefined : lancamento
  const { mutate, error, isPending } = useSalvarLancamento(atual, aoSalvar)
  const moedaDe = (id: string) => contas.find((conta) => conta.id === id)?.moeda ?? 'BRL'
  const moedasDiferentes = transferencia && contaDestinoId !== '' && moedaDe(contaId) !== moedaDe(contaDestinoId)
  const opcoesConta = opcoesDe(contas, [contaId, contaDestinoId])
  const ehCartao = (id: string) => contas.some((conta) => conta.id === id && conta.tipo === 'cartao')
  const variosFixos = repetir === 'fixa' || (escopo !== 'este' && atual?.serie?.tipo === 'fixa')
  const escolheFatura = !variosFixos && (ehCartao(contaId) || (transferencia && ehCartao(contaDestinoId)))
  const emSerie = atual?.serie && !atual.dataEfetiva

  const mudarTipo = (tipo: string) => {
    setValue('transferencia', tipo === 'transferencia')
    const novos = tipo === 'transferencia' ? getValues('itens').slice(0, 1) : getValues('itens')
    setValue(
      'itens',
      novos.map((i) => ({ ...i, tipo: tipo === 'receita' ? 'receita' : 'despesa', categoriaId: '' })),
    )
  }

  return (
    <form noValidate onSubmit={handleSubmit((dados) => mutate(comoDados(dados, moedasDiferentes, escolheFatura)))}>
      <FieldGroup>
        <Field>
          <FieldLabel htmlFor="tipo-lancamento">Tipo</FieldLabel>
          <Seletor
            id="tipo-lancamento"
            valor={transferencia ? 'transferencia' : itens[0].tipo}
            aoMudar={mudarTipo}
            opcoes={opcoesTipo}
          />
        </Field>
        <CampoTexto controle={control} nome="descricao" rotulo="Descrição" autoComplete="off" autoFocus />
        <Itens controle={control} moeda={moedaDe(contaId)} transferencia={transferencia} maisOpcoes={maisOpcoes} />
        <div className="grid gap-4 sm:grid-cols-2">
          <CampoOpcoes controle={control} nome="contaId" rotulo={transferencia ? 'Conta de origem' : 'Conta'} opcoes={opcoesConta} />
          {transferencia && (
            <CampoOpcoes
              controle={control}
              nome="contaDestinoId"
              rotulo="Conta de destino"
              opcoes={opcoesConta.filter(({ valor }) => valor !== contaId)}
            />
          )}
          {moedasDiferentes && (
            <CampoValor controle={control} nome="valorDestino" rotulo="Valor no destino" moeda={moedaDe(contaDestinoId)} />
          )}
          <CampoTexto controle={control} nome="dataPrevista" rotulo={ehCartao(contaId) ? 'Data da compra' : 'Vencimento'} type="date" />
          {escolheFatura && (
            <CampoOpcoes
              controle={control}
              nome="fatura"
              rotulo="Fatura"
              opcoes={opcoesFatura(dataPrevista, fatura)}
              vazio="Automática"
            />
          )}
        </div>
        <CampoLigado controle={control} nome="confirmado" rotulo="Já aconteceu" />
        {confirmado && <CampoTexto controle={control} nome="dataEfetiva" rotulo="Data em que aconteceu" type="date" />}
        {!atual && <Repeticao controle={control} />}
        {maisOpcoes && <Detalhes controle={control} />}
        <Button type="button" variant="ghost" size="sm" className="self-start" onClick={() => setMaisOpcoes(!maisOpcoes)}>
          {maisOpcoes ? 'Menos opções' : 'Mais opções'}
        </Button>
        {emSerie && <CampoOpcoes controle={control} nome="escopo" rotulo="Aplicar em" opcoes={opcoesEscopo} />}
        <AvisoErro erro={error} />
        <Button type="submit" disabled={isPending}>
          Salvar
        </Button>
      </FieldGroup>
    </form>
  )
}

type PropriedadesItens = ComControle & { moeda: string; transferencia: boolean; maisOpcoes: boolean }

function Itens({ controle, moeda, transferencia, maisOpcoes }: PropriedadesItens) {
  const { fields, append, remove } = useFieldArray({ control: controle, name: 'itens' })
  const itens = useWatch({ control: controle, name: 'itens' })
  const { data: categorias } = useCadastro('categorias')
  const { data: centros } = useCadastro('centros')
  const { data: projetos } = useCadastro('projetos')
  const dividido = fields.length > 1

  return (
    <>
      {fields.map((campo, indice) => {
        const item = itens[indice] ?? campo
        return (
          <FieldSet key={campo.id} className={dividido ? 'rounded-lg border p-3' : undefined}>
            {dividido && <FieldLegend variant="label">Item {indice + 1}</FieldLegend>}
            <div className="grid gap-4 sm:grid-cols-2">
              {dividido && <CampoOpcoes controle={controle} nome={`itens.${indice}.tipo`} rotulo="Tipo" opcoes={opcoesTipoItem} />}
              <CampoValor controle={controle} nome={`itens.${indice}.valor`} rotulo="Valor" moeda={moeda} />
              {!transferencia && (
                <CampoOpcoes
                  controle={controle}
                  nome={`itens.${indice}.categoriaId`}
                  rotulo="Categoria"
                  opcoes={opcoesCategoria(categorias, item.tipo, [item.categoriaId])}
                  vazio="Sem categoria"
                />
              )}
              {maisOpcoes && (
                <>
                  <CampoOpcoes
                    controle={controle}
                    nome={`itens.${indice}.centroId`}
                    rotulo="Centro"
                    opcoes={opcoesDe(centros, [item.centroId])}
                    vazio="Nenhum"
                  />
                  <CampoOpcoes
                    controle={controle}
                    nome={`itens.${indice}.projetoId`}
                    rotulo="Projeto"
                    opcoes={opcoesDe(projetos, [item.projetoId])}
                    vazio="Nenhum"
                  />
                </>
              )}
            </div>
            {dividido && (
              <Button type="button" variant="ghost" size="sm" className="self-start" onClick={() => remove(indice)}>
                Remover item
              </Button>
            )}
          </FieldSet>
        )
      })}
      {maisOpcoes && !transferencia && (
        <Button
          type="button"
          variant="outline"
          size="sm"
          className="self-start"
          onClick={() => append({ ...itemVazio, tipo: itens[0].tipo })}
        >
          Dividir em mais um item
        </Button>
      )}
    </>
  )
}

function Repeticao({ controle }: ComControle) {
  const repetir = useWatch({ control: controle, name: 'repetir' })
  return (
    <div className="grid gap-4 sm:grid-cols-2">
      <CampoOpcoes controle={controle} nome="repetir" rotulo="Repetição" opcoes={opcoesRepetir} />
      {repetir !== 'nao' && (
        <>
          <CampoOpcoes controle={controle} nome="frequencia" rotulo="Frequência" opcoes={opcoesFrequencia} />
          <CampoOpcoes controle={controle} nome="fimDeSemana" rotulo="Se cair no fim de semana" opcoes={opcoesFimDeSemana} />
        </>
      )}
      {repetir === 'parcelada' && (
        <CampoTexto
          controle={controle}
          nome="parcelas"
          rotulo="Parcelas"
          ajuda="O valor informado é o total da compra"
          inputMode="numeric"
          autoComplete="off"
        />
      )}
    </div>
  )
}

function Detalhes({ controle }: ComControle) {
  const { data: contatos } = useCadastro('contatos')
  const contatoId = useWatch({ control: controle, name: 'contatoId' })
  return (
    <>
      <div className="grid gap-4 sm:grid-cols-2">
        <CampoOpcoes controle={controle} nome="contatoId" rotulo="Contato" opcoes={opcoesDe(contatos, [contatoId])} vazio="Nenhum" />
        <CampoOpcoes controle={controle} nome="formaPagamento" rotulo="Forma de pagamento" opcoes={opcoesForma} vazio="Não informada" />
        <CampoTexto
          controle={controle}
          nome="dataCompetencia"
          rotulo="Competência"
          ajuda="Em branco, vale o vencimento"
          type="date"
        />
      </div>
      <Tags controle={controle} />
      <Controller
        control={controle}
        name="observacao"
        render={({ field, fieldState }) => (
          <Field data-invalid={fieldState.invalid}>
            <FieldLabel htmlFor="observacao-lancamento">Observação</FieldLabel>
            <Textarea id="observacao-lancamento" {...field} />
            <FieldError errors={[fieldState.error]} />
          </Field>
        )}
      />
    </>
  )
}

function Tags({ controle }: ComControle) {
  const { data: tags } = useCadastro('tags')
  return (
    <Controller
      control={controle}
      name="tagIds"
      render={({ field }) => {
        const opcoes = opcoesDe(tags, field.value)
        if (opcoes.length === 0) return <></>
        return (
          <FieldSet>
            <FieldLegend variant="label">Tags</FieldLegend>
            <div className="flex flex-wrap gap-x-4 gap-y-3">
              {opcoes.map(({ valor, rotulo }) => (
                <label key={valor} className="flex items-center gap-2 text-sm">
                  <Checkbox
                    checked={field.value.includes(valor)}
                    onCheckedChange={(marcada) =>
                      field.onChange(marcada ? [...field.value, valor] : field.value.filter((id) => id !== valor))
                    }
                  />
                  {rotulo}
                </label>
              ))}
            </div>
          </FieldSet>
        )
      }}
    />
  )
}
