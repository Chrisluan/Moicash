import { useState } from 'react'
import { Link } from 'react-router'
import { Button } from '@/components/ui/button'
import { Vazio } from '@/componentes/Estados'
import { usePodeEditar } from '@/features/conta/useAcesso'
import { EnvioArquivo } from '@/features/importacao/EnvioArquivo'
import { Revisao } from '@/features/importacao/Revisao'
import type { Linha, Resultado } from '@/features/importacao/useImportacao'

export function PaginaImportar() {
  const podeEditar = usePodeEditar('lancamentos')
  const [linhas, setLinhas] = useState<Linha[]>()
  const [resultado, setResultado] = useState<Resultado>()
  const recomecar = () => {
    setLinhas(undefined)
    setResultado(undefined)
  }

  return (
    <>
      <h1 className="text-2xl font-semibold tracking-tight">Importar lançamentos</h1>
      {!podeEditar ? (
        <Vazio titulo="Sem permissão" descricao="Você precisa poder editar lançamentos para importar." />
      ) : resultado ? (
        <Conclusao resultado={resultado} aoRecomecar={recomecar} />
      ) : linhas ? (
        <Revisao linhas={linhas} aoVoltar={recomecar} aoTerminar={setResultado} />
      ) : (
        <EnvioArquivo aoLer={setLinhas} />
      )}
    </>
  )
}

function Conclusao({ resultado: { criados, casados, repetidos }, aoRecomecar }: { resultado: Resultado; aoRecomecar: () => void }) {
  const partes = [`${criados} criados`, `${casados} casados com lançamentos existentes`]
  if (repetidos > 0) partes.push(`${repetidos} já estavam importados`)
  return (
    <div role="status" className="flex flex-col gap-4">
      <Vazio titulo="Importação concluída" descricao={`${partes.join(', ')}.`} />
      <div className="flex flex-wrap gap-2">
        <Button asChild>
          <Link to="/lancamentos">Ver lançamentos</Link>
        </Button>
        <Button variant="outline" onClick={aoRecomecar}>
          Importar outro arquivo
        </Button>
      </div>
    </div>
  )
}
