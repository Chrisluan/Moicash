import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { PlusIcon, Trash2Icon } from 'lucide-react'
import { useFieldArray, useForm } from 'react-hook-form'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { CampoOpcoes } from '@/componentes/CampoOpcoes'
import { CampoTexto } from '@/componentes/CampoTexto'
import { CampoValor } from '@/componentes/CampoValor'
import { AvisoErro } from '@/componentes/Estados'
import { textoObrigatorio } from '@/features/autenticacao/esquemas'
import { opcoesDe } from '@/features/cadastros/opcoes'
import { useCadastro } from '@/features/cadastros/recursos'
import { alvoDe, type Proposta } from '@/features/propostas/situacoes'
import { api, exigir } from '@/lib/api'
import { hojeIso } from '@/lib/formatos'

const esquema = z
  .object({
    titulo: textoObrigatorio('Informe o título'),
    contatoId: z.string().min(1, 'Escolha o cliente'),
    data: z.string().min(1, 'Informe a data'),
    validaAte: z.string(),
    itens: z
      .array(
        z.object({
          descricao: z.string().trim().min(1, 'Descreva o item').max(200, 'Use até 200 caracteres'),
          quantidade: z.string().trim().regex(/^\d{1,7}([.,]\d{1,10})?$/, 'Informe a quantidade'),
          valor: z.number(),
        }),
      )
      .min(1),
    desconto: z.number(),
    observacao: z.string().max(1000, 'Use até 1000 caracteres'),
  })
  .refine(({ data, validaAte }) => validaAte === '' || validaAte >= data, { path: ['validaAte'], message: 'A validade deve ser depois da data' })

type Formulario = z.infer<typeof esquema>

const itemVazio = { descricao: '', quantidade: '1', valor: 0 }

function valoresDe(atual?: Proposta): Formulario {
  return {
    titulo: atual?.titulo ?? '',
    contatoId: atual?.contatoId ?? '',
    data: atual?.data ?? hojeIso(),
    validaAte: atual?.validaAte ?? '',
    itens: atual?.itens.map(({ descricao, quantidade, valorUnitarioCentavos }) => ({
      descricao,
      quantidade: quantidade.replace('.', ','),
      valor: valorUnitarioCentavos,
    })) ?? [itemVazio],
    desconto: atual?.descontoCentavos ?? 0,
    observacao: atual?.observacao ?? '',
  }
}

export function FormularioProposta({ atual, aoSalvar }: { atual?: Proposta; aoSalvar: (proposta: Proposta) => void }) {
  const { control, handleSubmit } = useForm<Formulario>({ resolver: zodResolver(esquema), defaultValues: valoresDe(atual) })
  const { fields, append, remove } = useFieldArray({ control, name: 'itens' })
  const { data: contatos } = useCadastro('contatos')
  const consultas = useQueryClient()
  const { mutate, error, isPending } = useMutation({
    mutationFn: ({ itens, desconto, validaAte, observacao, ...dados }: Formulario) => {
      const body = {
        ...dados,
        validaAte: validaAte || null,
        observacao: observacao || null,
        descontoCentavos: desconto,
        itens: itens.map(({ descricao, quantidade, valor }) => ({
          descricao,
          quantidade: quantidade.replace(',', '.'),
          valorUnitarioCentavos: valor,
        })),
      }
      return atual ? exigir(api.PUT('/api/propostas/{id}', { params: alvoDe(atual), body })) : exigir(api.POST('/api/propostas', { body }))
    },
    onSuccess: async (proposta) => {
      aoSalvar(proposta)
      await consultas.invalidateQueries({ queryKey: ['propostas'] })
    },
  })

  return (
    <form noValidate onSubmit={handleSubmit((dados) => mutate(dados))}>
      <FieldGroup>
        <CampoTexto controle={control} nome="titulo" rotulo="Título" autoComplete="off" />
        <CampoOpcoes controle={control} nome="contatoId" rotulo="Cliente" opcoes={opcoesDe(contatos, [atual?.contatoId ?? ''])} />
        <div className="grid gap-4 sm:grid-cols-2">
          <CampoTexto controle={control} nome="data" rotulo="Data" type="date" />
          <CampoTexto controle={control} nome="validaAte" rotulo="Válida até" type="date" />
        </div>
        {fields.map(({ id }, indice) => (
          <fieldset key={id} className="flex flex-col gap-3 rounded-lg border p-3">
            <legend className="px-1 text-sm font-medium">Item {indice + 1}</legend>
            <CampoTexto controle={control} nome={`itens.${indice}.descricao`} rotulo="Descrição" autoComplete="off" />
            <div className="grid grid-cols-2 gap-3">
              <CampoTexto controle={control} nome={`itens.${indice}.quantidade`} rotulo="Quantidade" inputMode="decimal" autoComplete="off" />
              <CampoValor controle={control} nome={`itens.${indice}.valor`} rotulo="Valor unitário" />
            </div>
            {fields.length > 1 && (
              <Button type="button" variant="ghost" size="sm" className="self-start" onClick={() => remove(indice)}>
                <Trash2Icon />
                Remover item {indice + 1}
              </Button>
            )}
          </fieldset>
        ))}
        <Button type="button" variant="outline" onClick={() => append(itemVazio)}>
          <PlusIcon />
          Adicionar item
        </Button>
        <CampoValor controle={control} nome="desconto" rotulo="Desconto" />
        <CampoTexto controle={control} nome="observacao" rotulo="Observação" autoComplete="off" />
        <AvisoErro erro={error} />
        <Button type="submit" disabled={isPending}>
          Salvar
        </Button>
      </FieldGroup>
    </form>
  )
}
