import { useId } from 'react'
import { type Control, useController, useWatch } from 'react-hook-form'
import { Field, FieldLabel } from '@/components/ui/field'
import { Switch } from '@/components/ui/switch'
import { CampoOpcoes } from '@/componentes/CampoOpcoes'
import { Seletor } from '@/componentes/Seletor'
import { useCadastro } from '@/features/cadastros/recursos'
import type { DadosPapel } from '@/features/membros/esquemaPapel'
import { modulos, niveis, type Papel, papeisAtribuiveis, rotulosModulo, rotulosNivel, rotulosPapel } from '@/features/membros/papeis'

const opcoesNivel = niveis.map((valor) => ({ valor, rotulo: rotulosNivel[valor] }))

export function CamposPapel({ controle, autor }: { controle: Control<DadosPapel>; autor: Papel }) {
  const papel = useWatch({ control: controle, name: 'papel' })
  const opcoesPapel = papeisAtribuiveis(autor).map((valor) => ({ valor, rotulo: rotulosPapel[valor] }))

  return (
    <>
      <CampoOpcoes controle={controle} nome="papel" rotulo="Papel" opcoes={opcoesPapel} />
      {papel === 'personalizado' && (
        <div className="grid gap-4 sm:grid-cols-2">
          {modulos.map((modulo) => (
            <CampoOpcoes
              key={modulo}
              controle={controle}
              nome={`permissoes.${modulo}`}
              rotulo={rotulosModulo[modulo]}
              opcoes={opcoesNivel}
            />
          ))}
        </div>
      )}
      {papel === 'personalizado' && <CamposConta controle={controle} />}
    </>
  )
}

function CamposConta({ controle }: { controle: Control<DadosPapel> }) {
  const id = useId()
  const { data: contas } = useCadastro('contas')
  const { field } = useController({ control: controle, name: 'contas' })
  const limitar = (ligado: boolean) => field.onChange(ligado ? {} : null)

  return (
    <>
      <Field orientation="horizontal">
        <Switch id={id} checked={field.value !== null} onCheckedChange={limitar} />
        <FieldLabel htmlFor={id}>Limitar a algumas contas</FieldLabel>
      </Field>
      {field.value !== null && (
        <div className="grid gap-4 sm:grid-cols-2">
          {contas?.map((conta) => (
            <Field key={conta.id}>
              <FieldLabel htmlFor={`${id}-${conta.id}`}>{conta.nome}</FieldLabel>
              <Seletor
                id={`${id}-${conta.id}`}
                valor={field.value?.[conta.id] ?? 'nenhum'}
                aoMudar={(nivel) => field.onChange({ ...field.value, [conta.id]: nivel })}
                opcoes={opcoesNivel}
              />
            </Field>
          ))}
        </div>
      )}
    </>
  )
}
