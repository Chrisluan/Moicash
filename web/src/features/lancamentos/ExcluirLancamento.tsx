import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { FieldGroup } from '@/components/ui/field'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { Seletor } from '@/componentes/Seletor'
import { opcoesEscopo } from '@/features/lancamentos/rotulos'
import { type Escopo, type Lancamento, useAcaoLancamento } from '@/features/lancamentos/useLancamentos'

export function ExcluirLancamento({ lancamento, aoFechar }: { lancamento: Lancamento; aoFechar: () => void }) {
  const [escopo, setEscopo] = useState<Escopo>('este')
  const { mutate, isPending } = useAcaoLancamento()
  const { id, rev, descricao, serie, dataEfetiva } = lancamento
  const excluir = () => mutate({ acao: 'excluir', id, rev, escopo }, { onSettled: aoFechar })

  return (
    <JanelaEdicao aberta aoMudar={aoFechar} titulo="Excluir lançamento?" descricao={`${descricao} deixa de contar nos saldos.`}>
      <FieldGroup>
        {serie && !dataEfetiva && (
          <Seletor rotulo="Excluir" valor={escopo} aoMudar={(valor) => setEscopo(valor as Escopo)} opcoes={opcoesEscopo} />
        )}
        <Button variant="destructive" disabled={isPending} onClick={excluir}>
          Excluir
        </Button>
      </FieldGroup>
    </JanelaEdicao>
  )
}
