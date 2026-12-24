import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { useForm, useWatch } from 'react-hook-form'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoOpcoes } from '@/componentes/CampoOpcoes'
import { CampoTexto } from '@/componentes/CampoTexto'
import { CampoValor } from '@/componentes/CampoValor'
import { AvisoErro } from '@/componentes/Estados'
import { type Resumo, useInvalidarFinancas } from '@/features/cadastros/recursos'
import { NUMERO, opcoesTipo, paraApi, paraTela, provento, semValor, tipos } from '@/features/investimentos/classes'
import { api, type Esquemas, exigir } from '@/lib/api'
import { hojeIso } from '@/lib/formatos'

const esquema = z
  .object({
    ativoId: z.string().min(1, 'Escolha o investimento'),
    tipo: z.enum(tipos),
    data: z.string().min(1, 'Informe a data'),
    quantidade: z.string().trim(),
    valor: z.number(),
    custos: z.number(),
    retido: z.number(),
    cambio: z.string().trim().regex(/^$|^\d{1,12}([.,]\d{1,10})?$/, 'Informe a cotação, como 5,43'),
    instituicao: z.string().max(60, 'Use até 60 caracteres'),
  })
  .refine(({ tipo, quantidade }) => provento(tipo) || NUMERO.test(quantidade), { path: ['quantidade'], message: 'Informe a quantidade' })

type Formulario = z.infer<typeof esquema>
type Propriedades = { atual?: Esquemas['OperacaoResumo']; ativos: Resumo<'ativos'>[]; ativoInicial: string; aoSalvar: () => void }

export function FormularioOperacao({ atual, ativos, ativoInicial, aoSalvar }: Propriedades) {
  const invalidar = useInvalidarFinancas()
  const { control, handleSubmit, setValue } = useForm<Formulario>({
    resolver: zodResolver(esquema),
    defaultValues: {
      ativoId: atual?.ativoId ?? ativoInicial,
      tipo: atual?.tipo ?? 'compra',
      data: atual?.data ?? hojeIso(),
      quantidade: atual && !provento(atual.tipo) ? paraTela(atual.quantidade) : '',
      valor: atual?.valorCentavos ?? 0,
      custos: atual?.custosCentavos ?? 0,
      retido: atual?.impostoRetidoCentavos ?? 0,
      cambio: atual ? paraTela(atual.cambio) : '',
      instituicao: atual?.instituicao ?? '',
    },
  })
  const [ativoId, tipo] = useWatch({ control, name: ['ativoId', 'tipo'] })
  const ativo = ativos.find(({ id }) => id === ativoId)
  const estrangeiro = ativo !== undefined && ativo.moeda !== 'BRL'
  const { mutate, error, isPending } = useMutation({
    mutationFn: (dados: Formulario) => {
      const comValor = !semValor(dados.tipo)
      const body = {
        ativoId: dados.ativoId,
        tipo: dados.tipo,
        data: dados.data,
        quantidade: provento(dados.tipo) ? null : paraApi(dados.quantidade),
        valorCentavos: comValor ? dados.valor : 0,
        custosCentavos: comValor ? dados.custos : 0,
        impostoRetidoCentavos: comValor ? dados.retido : 0,
        cambio: estrangeiro && dados.cambio ? paraApi(dados.cambio) : null,
        instituicao: dados.instituicao || null,
      }
      return atual
        ? exigir(api.PUT('/api/operacoes/{id}', { params: { path: { id: atual.id }, header: { 'If-Match': `"${atual.rev}"` } }, body }))
        : exigir(api.POST('/api/operacoes', { body }))
    },
    onSuccess: async () => {
      aoSalvar()
      await invalidar()
    },
  })
  const opcoes = ativos.filter(({ id, arquivada }) => !arquivada || id === atual?.ativoId)

  return (
    <form noValidate onSubmit={handleSubmit((dados) => mutate(dados))}>
      <FieldGroup>
        <CampoOpcoes
          controle={control}
          nome="ativoId"
          rotulo="Investimento"
          opcoes={opcoes.map(({ id, nome, codigo }) => ({ valor: id, rotulo: codigo ? `${codigo} · ${nome}` : nome }))}
          aoMudar={() => setValue('tipo', 'compra')}
        />
        <CampoOpcoes controle={control} nome="tipo" rotulo="Tipo" opcoes={opcoesTipo(ativo?.classe)} />
        <CampoTexto controle={control} nome="data" rotulo="Data" type="date" />
        {!provento(tipo) && (
          <CampoTexto
            controle={control}
            nome="quantidade"
            rotulo={tipo === 'desdobramento' ? 'Cada unidade vira' : 'Quantidade'}
            ajuda={tipo === 'desdobramento' ? 'Desdobramento de 1 para 10: informe 10. Grupamento de 10 para 1: informe 0,1.' : undefined}
            inputMode="decimal"
            autoComplete="off"
          />
        )}
        {tipo === 'exercicio' && (
          <p className="text-sm text-muted-foreground">
            O exercício encerra a opção sem ganho nem perda. Registre também a compra ou a venda da ação, com o prêmio já somado ou descontado no valor.
          </p>
        )}
        {!semValor(tipo) && (
          <div className="grid gap-4 sm:grid-cols-2">
            <CampoValor controle={control} nome="valor" rotulo={provento(tipo) ? 'Valor bruto' : 'Valor total'} moeda={ativo?.moeda} />
            <CampoValor controle={control} nome="custos" rotulo="Taxas e corretagem" moeda={ativo?.moeda} />
            <CampoValor controle={control} nome="retido" rotulo="Imposto retido" moeda={ativo?.moeda} />
          </div>
        )}
        {estrangeiro && (
          <CampoTexto
            controle={control}
            nome="cambio"
            rotulo={`Quanto vale 1 ${ativo.moeda} em reais`}
            ajuda="Em branco, usa a cotação cadastrada em Contas para a data."
            inputMode="decimal"
            autoComplete="off"
          />
        )}
        <CampoTexto controle={control} nome="instituicao" rotulo="Corretora" autoComplete="off" />
        <AvisoErro erro={error} />
        <Button type="submit" disabled={isPending}>
          Salvar
        </Button>
      </FieldGroup>
    </form>
  )
}
