import { zodResolver } from '@hookform/resolvers/zod'
import { useForm, useWatch } from 'react-hook-form'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoLigado } from '@/componentes/CampoLigado'
import { CampoOpcoes } from '@/componentes/CampoOpcoes'
import { CampoTexto } from '@/componentes/CampoTexto'
import { AvisoErro } from '@/componentes/Estados'
import {
  comoDados,
  definicoes,
  esquemaCadastro,
  type Formulario,
  opcoesCarneLeao,
  type RecursoSimples,
  valoresIniciais,
} from '@/features/cadastros/definicoes'
import { BuscarDados } from '@/features/cadastros/BuscarDados'
import { opcoesCategoria, opcoesDe } from '@/features/cadastros/opcoes'
import { type Resumo, useCadastro, useSalvar } from '@/features/cadastros/recursos'

type Propriedades = { recurso: RecursoSimples; atual?: Resumo<RecursoSimples>; aoSalvar: () => void }

export function FormularioCadastro({ recurso, atual, aoSalvar }: Propriedades) {
  const { campos, tipos } = definicoes[recurso]
  const { control, handleSubmit, setValue } = useForm<Formulario>({
    resolver: zodResolver(esquemaCadastro),
    defaultValues: valoresIniciais(recurso, atual),
  })
  const tipo = useWatch({ control, name: 'tipo' })
  const { data: categorias } = useCadastro('categorias')
  const superiores = opcoesCategoria(categorias, tipo).filter(({ valor }) => valor !== atual?.id)
  const { data: centros } = useCadastro('centros')
  const { data: projetos } = useCadastro('projetos')
  const { data: contatos } = useCadastro('contatos')
  const { mutate, error, isPending } = useSalvar(recurso, atual, aoSalvar)

  const preencher = (achados: Partial<Formulario>) => {
    for (const [campo, valor] of Object.entries(achados)) setValue(campo as keyof Formulario, valor, { shouldDirty: true })
  }

  return (
    <form noValidate onSubmit={handleSubmit((dados) => mutate(comoDados(recurso, dados)))}>
      <FieldGroup>
        <CampoTexto controle={control} nome="nome" rotulo={recurso === 'regras' ? 'Quando a descrição tiver' : 'Nome'} autoComplete="off" />
        {campos.includes('tipo') && <CampoOpcoes controle={control} nome="tipo" rotulo="Tipo" opcoes={tipos} aoMudar={() => setValue('carneLeao', '')} />}
        {campos.includes('paiId') && (
          <CampoOpcoes controle={control} nome="paiId" rotulo="Dentro de" opcoes={superiores} vazio="Nenhuma" />
        )}
        {campos.includes('carneLeao') && (
          <CampoOpcoes controle={control} nome="carneLeao" rotulo="No carnê-leão" opcoes={opcoesCarneLeao(tipo)} vazio="Não entra" />
        )}
        {campos.includes('inicio') && <CampoTexto controle={control} nome="inicio" rotulo="Início" type="date" />}
        {campos.includes('fim') && <CampoTexto controle={control} nome="fim" rotulo="Fim" type="date" />}
        {campos.includes('documento') && (
          <>
            <CampoTexto controle={control} nome="documento" rotulo="CPF ou CNPJ" autoComplete="off" />
            <BuscarDados controle={control} aoAchar={(achados) => preencher(achados)} />
          </>
        )}
        {campos.includes('email') && <CampoTexto controle={control} nome="email" rotulo="E-mail" type="email" autoComplete="off" />}
        {campos.includes('telefone') && (
          <CampoTexto controle={control} nome="telefone" rotulo="Telefone" type="tel" autoComplete="off" />
        )}
        {campos.includes('endereco') && <CampoTexto controle={control} nome="endereco" rotulo="Endereço ou CEP" autoComplete="off" />}
        {campos.includes('categoriaId') && (
          <>
            <CampoOpcoes
              controle={control}
              nome="categoriaId"
              rotulo="Categoria"
              opcoes={[...opcoesCategoria(categorias, 'despesa'), ...opcoesCategoria(categorias, 'receita')]}
              vazio="Não preencher"
            />
            <CampoOpcoes controle={control} nome="centroId" rotulo="Centro" opcoes={opcoesDe(centros)} vazio="Não preencher" />
            <CampoOpcoes controle={control} nome="projetoId" rotulo="Projeto" opcoes={opcoesDe(projetos)} vazio="Não preencher" />
            <CampoOpcoes controle={control} nome="contatoId" rotulo="Contato" opcoes={opcoesDe(contatos)} vazio="Não preencher" />
          </>
        )}
        {atual && <CampoLigado controle={control} nome="arquivada" rotulo="Arquivado" />}
        <AvisoErro erro={error} />
        <Button type="submit" disabled={isPending}>
          Salvar
        </Button>
      </FieldGroup>
    </form>
  )
}
