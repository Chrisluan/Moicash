import { zodResolver } from '@hookform/resolvers/zod'
import { useForm, useWatch } from 'react-hook-form'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoLigado } from '@/componentes/CampoLigado'
import { CampoOpcoes } from '@/componentes/CampoOpcoes'
import { CampoTexto } from '@/componentes/CampoTexto'
import { CampoValor } from '@/componentes/CampoValor'
import { AvisoErro } from '@/componentes/Estados'
import { textoObrigatorio } from '@/features/autenticacao/esquemas'
import { opcoesCategoria, opcoesDe } from '@/features/cadastros/opcoes'
import { type Resumo, useCadastro, useSalvar } from '@/features/cadastros/recursos'
import { opcoesTipoMeta, rotulosTipoMeta, type TipoMeta } from '@/features/metas/tipos'
import { useMoedas } from '@/features/relatorios/useRelatorios'
import { hojeIso } from '@/lib/formatos'

const comAlvo: string[] = ['categoria', 'centro', 'projeto']

const esquema = z
  .object({
    nome: textoObrigatorio('Informe o nome'),
    tipo: z.string(),
    alvoId: z.string(),
    valor: z.number().positive('Informe o valor'),
    moeda: z.string(),
    inicio: z.string().min(1, 'Informe o início'),
    fim: z.string(),
    arquivada: z.boolean(),
  })
  .refine(({ tipo, alvoId }) => !comAlvo.includes(tipo) || alvoId !== '', { path: ['alvoId'], message: 'Escolha uma opção' })
  .refine(({ inicio, fim }) => fim === '' || fim >= inicio, { path: ['fim'], message: 'O fim deve ser depois do início' })

type Formulario = z.infer<typeof esquema>

function valoresDe(atual: Resumo<'metas'> | undefined, moeda: string): Formulario {
  return {
    nome: atual?.nome ?? '',
    tipo: atual?.tipo ?? 'categoria',
    alvoId: atual?.categoriaId ?? atual?.centroId ?? atual?.projetoId ?? '',
    valor: atual?.valorCentavos ?? 0,
    moeda: atual?.moeda ?? moeda,
    inicio: atual?.inicio.slice(0, 7) ?? hojeIso().slice(0, 7),
    fim: atual?.fim?.slice(0, 7) ?? '',
    arquivada: atual?.arquivada ?? false,
  }
}

function comoDados({ alvoId, inicio, fim, tipo, valor, ...dados }: Formulario) {
  const alvo = (esperado: TipoMeta) => (tipo === esperado ? alvoId : null)
  return {
    ...dados,
    tipo: tipo as TipoMeta,
    valorCentavos: valor,
    inicio: `${inicio}-01`,
    fim: fim ? `${fim}-01` : null,
    categoriaId: alvo('categoria'),
    centroId: alvo('centro'),
    projetoId: alvo('projeto'),
  }
}

export function FormularioMeta({ atual, aoSalvar }: { atual?: Resumo<'metas'>; aoSalvar: () => void }) {
  const { moedas, principal } = useMoedas()
  const { control, handleSubmit, setValue } = useForm<Formulario>({
    resolver: zodResolver(esquema),
    defaultValues: valoresDe(atual, principal),
  })
  const [tipo, alvoId, moeda] = useWatch({ control, name: ['tipo', 'alvoId', 'moeda'] })
  const { data: categorias } = useCadastro('categorias')
  const { data: centros } = useCadastro('centros')
  const { data: projetos } = useCadastro('projetos')
  const opcoes = {
    categoria: [...opcoesCategoria(categorias, 'despesa', [alvoId]), ...opcoesCategoria(categorias, 'receita', [alvoId])],
    centro: opcoesDe(centros, [alvoId]),
    projeto: opcoesDe(projetos, [alvoId]),
  }
  const { mutate, error, isPending } = useSalvar('metas', atual, aoSalvar)

  return (
    <form noValidate onSubmit={handleSubmit((dados) => mutate(comoDados(dados)))}>
      <FieldGroup>
        <CampoTexto controle={control} nome="nome" rotulo="Nome" autoComplete="off" />
        <div className="grid gap-4 sm:grid-cols-2">
          <CampoOpcoes
            controle={control}
            nome="tipo"
            rotulo="Tipo"
            opcoes={opcoesTipoMeta}
            aoMudar={() => setValue('alvoId', '')}
          />
          {comAlvo.includes(tipo) && (
            <CampoOpcoes
              controle={control}
              nome="alvoId"
              rotulo={rotulosTipoMeta[tipo as TipoMeta]}
              opcoes={opcoes[tipo as keyof typeof opcoes]}
            />
          )}
          <CampoValor
            controle={control}
            nome="valor"
            rotulo={tipo === 'projeto' ? 'Valor total' : 'Valor por mês'}
            moeda={moeda}
          />
          {moedas.length > 1 && (
            <CampoOpcoes controle={control} nome="moeda" rotulo="Moeda" opcoes={moedas.map((m) => ({ valor: m, rotulo: m }))} />
          )}
          <CampoTexto controle={control} nome="inicio" rotulo="Primeiro mês" type="month" />
          <CampoTexto controle={control} nome="fim" rotulo="Último mês" ajuda="Em branco, vale todo mês" type="month" />
        </div>
        {atual && <CampoLigado controle={control} nome="arquivada" rotulo="Arquivada" />}
        <AvisoErro erro={error} />
        <Button type="submit" disabled={isPending}>
          Salvar
        </Button>
      </FieldGroup>
    </form>
  )
}
