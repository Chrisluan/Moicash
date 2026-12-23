import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { Confirmacao } from '@/componentes/Confirmacao'
import { AvisoErro } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { Seletor } from '@/componentes/Seletor'
import { opcoesCategoria, opcoesDe } from '@/features/cadastros/opcoes'
import { useCadastro } from '@/features/cadastros/recursos'
import { type Lancamento, useLote } from '@/features/lancamentos/useLancamentos'

const MAXIMO = 100

export function BarraLote({ selecionados, aoConcluir }: { selecionados: Lancamento[]; aoConcluir: () => void }) {
  const [editando, setEditando] = useState(false)
  const { mutate, isPending } = useLote(aoConcluir)
  const alvos = selecionados.map(({ id, rev }) => ({ id, rev }))
  const bloqueado = isPending || alvos.length > MAXIMO

  return (
    <div role="toolbar" aria-label="Ações em lote" className="flex flex-wrap items-center gap-2 rounded-xl border bg-muted p-2 pl-4">
      <span className="mr-auto text-sm">
        {alvos.length} {alvos.length === 1 ? 'selecionado' : 'selecionados'}
        {alvos.length > MAXIMO && ` (máximo ${MAXIMO})`}
      </span>
      <Button size="sm" variant="outline" disabled={bloqueado} onClick={() => mutate({ acao: 'confirmar', alvos })}>
        Confirmar
      </Button>
      <Button size="sm" variant="outline" disabled={bloqueado} onClick={() => setEditando(true)}>
        Editar
      </Button>
      <Confirmacao
        gatilho={
          <Button size="sm" variant="destructive" disabled={bloqueado}>
            Excluir
          </Button>
        }
        titulo="Excluir selecionados?"
        descricao="Os lançamentos deixam de contar nos saldos."
        acao="Excluir"
        aoConfirmar={() => mutate({ acao: 'excluir', alvos })}
      />
      <JanelaEdicao
        aberta={editando}
        aoMudar={setEditando}
        titulo="Editar em lote"
        descricao="Só o que você preencher será alterado."
      >
        <Edicao selecionados={selecionados} aoConcluir={aoConcluir} />
      </JanelaEdicao>
    </div>
  )
}

function Edicao({ selecionados, aoConcluir }: { selecionados: Lancamento[]; aoConcluir: () => void }) {
  const [edicao, setEdicao] = useState({ contaId: '', categoriaId: '', centroId: '', projetoId: '', contatoId: '' })
  const { data: contas } = useCadastro('contas')
  const { data: categorias } = useCadastro('categorias')
  const { data: centros } = useCadastro('centros')
  const { data: projetos } = useCadastro('projetos')
  const { data: contatos } = useCadastro('contatos')
  const { mutate, error, isPending } = useLote(aoConcluir)
  const mudar = (campo: keyof typeof edicao) => (valor: string) => setEdicao({ ...edicao, [campo]: valor })
  const tipos = new Set(selecionados.flatMap(({ itens }) => itens.map(({ tipo }) => tipo)))
  const tipoUnico = tipos.has('receita') ? (tipos.has('despesa') ? '' : 'receita') : 'despesa'
  const preenchidos = Object.entries(edicao).filter(([, valor]) => valor)
  const salvar = () =>
    mutate({
      acao: 'editar',
      alvos: selecionados.map(({ id, rev }) => ({ id, rev })),
      edicao: Object.fromEntries(preenchidos),
    })

  return (
    <FieldGroup>
      <Seletor rotulo="Conta" valor={edicao.contaId} aoMudar={mudar('contaId')} opcoes={opcoesDe(contas)} vazio="Manter a conta" />
      <Seletor
        rotulo="Categoria"
        valor={edicao.categoriaId}
        aoMudar={mudar('categoriaId')}
        opcoes={opcoesCategoria(categorias, tipoUnico)}
        vazio="Manter a categoria"
      />
      <Seletor rotulo="Centro" valor={edicao.centroId} aoMudar={mudar('centroId')} opcoes={opcoesDe(centros)} vazio="Manter o centro" />
      <Seletor rotulo="Projeto" valor={edicao.projetoId} aoMudar={mudar('projetoId')} opcoes={opcoesDe(projetos)} vazio="Manter o projeto" />
      <Seletor rotulo="Contato" valor={edicao.contatoId} aoMudar={mudar('contatoId')} opcoes={opcoesDe(contatos)} vazio="Manter o contato" />
      <AvisoErro erro={error} />
      <Button disabled={preenchidos.length === 0 || isPending} onClick={salvar}>
        Aplicar
      </Button>
    </FieldGroup>
  )
}
