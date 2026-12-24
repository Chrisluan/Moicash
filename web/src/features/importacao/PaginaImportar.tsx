import { useState } from 'react'
import { Link } from 'react-router'
import { Button } from '@/components/ui/button'
import { Vazio } from '@/componentes/Estados'
import { usePodeEditar } from '@/features/conta/useAcesso'
import { EnvioArquivo } from '@/features/importacao/EnvioArquivo'
import { Revisao } from '@/features/importacao/Revisao'
import type { Linha, Resultado, ResultadoCopia } from '@/features/importacao/useImportacao'

export function PaginaImportar() {
  const podeEditar = usePodeEditar('lancamentos')
  const [lido, setLido] = useState<{ linhas: Linha[]; doBanco: boolean }>()
  const [resultado, setResultado] = useState<Resultado>()
  const [copia, setCopia] = useState<ResultadoCopia>()
  const recomecar = () => {
    setLido(undefined)
    setResultado(undefined)
    setCopia(undefined)
  }

  return (
    <>
      <h1 className="text-2xl font-semibold tracking-tight">Importar lançamentos</h1>
      {!podeEditar ? (
        <Vazio titulo="Sem permissão" descricao="Você precisa poder editar lançamentos para importar." />
      ) : resultado ? (
        <Conclusao partes={partesDe(resultado)} aoRecomecar={recomecar} />
      ) : copia ? (
        <Conclusao partes={partesDaCopia(copia)} aoRecomecar={recomecar} />
      ) : lido ? (
        <Revisao linhas={lido.linhas} doBanco={lido.doBanco} aoVoltar={recomecar} aoTerminar={setResultado} />
      ) : (
        <EnvioArquivo aoLer={(linhas, doBanco) => setLido({ linhas, doBanco })} aoRestaurar={setCopia} />
      )}
    </>
  )
}

function partesDe({ criados, casados, repetidos }: Resultado) {
  const partes = [`${criados} criados`, `${casados} casados com lançamentos existentes`]
  if (repetidos > 0) partes.push(`${repetidos} já estavam importados`)
  return partes
}

const contar = (quantidade: number, singular: string, plural: string) => `${quantidade} ${quantidade === 1 ? singular : plural}`

function partesDaCopia({ lancamentos, cadastros, recorrencias, anexos, jaExistiam }: ResultadoCopia) {
  const partes = [
    contar(lancamentos, 'lançamento', 'lançamentos'),
    contar(cadastros, 'cadastro', 'cadastros'),
    contar(recorrencias, 'repetição', 'repetições'),
    contar(anexos, 'anexo', 'anexos'),
  ]
  if (jaExistiam > 0) partes.push(contar(jaExistiam, 'lançamento já existia e ficou como estava', 'lançamentos já existiam e ficaram como estavam'))
  return partes
}

function Conclusao({ partes, aoRecomecar }: { partes: string[]; aoRecomecar: () => void }) {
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
