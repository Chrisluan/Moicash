import { useId, useState } from 'react'
import { Button } from '@/components/ui/button'
import { Label } from '@/components/ui/label'
import { Progress } from '@/components/ui/progress'
import { Switch } from '@/components/ui/switch'
import { AvisoErro } from '@/componentes/Estados'
import { Seletor } from '@/componentes/Seletor'
import { useCadastro } from '@/features/cadastros/recursos'
import { LinhaRevisao } from '@/features/importacao/LinhaRevisao'
import { type Escolha, escolhaInicial, type Linha, type Resultado, useAplicar } from '@/features/importacao/useImportacao'

const POR_PAGINA = 50

const filtros: { valor: Linha['situacao']; rotulo: string }[] = [
  { valor: 'nova', rotulo: 'Novos' },
  { valor: 'casada', rotulo: 'Já lançados' },
  { valor: 'repetida', rotulo: 'Já importados' },
  { valor: 'invalida', rotulo: 'Com problema' },
]

type Propriedades = { linhas: Linha[]; doBanco?: boolean; aoVoltar: () => void; aoTerminar: (resultado: Resultado) => void }
type Mudanca = { escolha?: Escolha; categoriaId?: string | null }

export function Revisao({ linhas, doBanco = false, aoVoltar, aoTerminar }: Propriedades) {
  const [mudancas, setMudancas] = useState<Record<number, Mudanca>>({})
  const [filtro, setFiltro] = useState('')
  const [conciliar, setConciliar] = useState(doBanco)
  const id = useId()
  const [pagina, setPagina] = useState(0)
  const { data: contas } = useCadastro('contas')
  const { data: cartoes } = useCadastro('cartoes')
  const { data: categorias } = useCadastro('categorias')
  const { mutate, error, isPending, enviadas } = useAplicar(aoTerminar)

  const decisoes = linhas.map((linha) => ({
    linha,
    escolha: escolhaInicial(linha),
    categoriaId: linha.dados?.itens[0].categoriaId ?? null,
    ...mudancas[linha.numero],
  }))
  const importar = decisoes.filter(({ escolha }) => escolha !== 'ignorar').length
  const filtradas = decisoes.filter(({ linha }) => !filtro || linha.situacao === filtro)
  const paginas = Math.max(1, Math.ceil(filtradas.length / POR_PAGINA))
  const contar = (situacao: string) => linhas.filter((linha) => linha.situacao === situacao).length
  const contasPorId = new Map([...(contas ?? []), ...(cartoes ?? [])].map((conta) => [conta.id, conta]))

  return (
    <>
      <p className="text-sm text-muted-foreground">
        Confira antes de gravar. Lançamentos com o mesmo valor e até 3 dias de diferença são ligados aos que já existem, sem duplicar.
      </p>
      <div className="max-w-xs">
        <Seletor
          rotulo="Mostrar"
          valor={filtro}
          aoMudar={(valor) => {
            setFiltro(valor)
            setPagina(0)
          }}
          vazio={`Todos (${linhas.length})`}
          opcoes={filtros.map(({ valor, rotulo }) => ({ valor, rotulo: `${rotulo} (${contar(valor)})` }))}
        />
      </div>
      {filtradas.length === 0 ? (
        <p className="text-sm text-muted-foreground">Nenhuma linha nesta situação.</p>
      ) : (
        <ul className="divide-y rounded-xl border">
          {filtradas.slice(pagina * POR_PAGINA, (pagina + 1) * POR_PAGINA).map((decisao) => (
            <LinhaRevisao
              key={decisao.linha.numero}
              decisao={decisao}
              conta={contasPorId.get(decisao.linha.dados?.contaId ?? '')}
              categorias={categorias}
              desativada={isPending}
              aoMudar={(mudanca) =>
                setMudancas((atuais) => ({ ...atuais, [decisao.linha.numero]: { ...atuais[decisao.linha.numero], ...mudanca } }))
              }
            />
          ))}
        </ul>
      )}
      {paginas > 1 && (
        <div className="flex items-center gap-2 text-sm">
          <Button variant="outline" size="sm" disabled={pagina === 0} onClick={() => setPagina(pagina - 1)}>
            Anterior
          </Button>
          Página {pagina + 1} de {paginas}
          <Button variant="outline" size="sm" disabled={pagina + 1 === paginas} onClick={() => setPagina(pagina + 1)}>
            Próxima
          </Button>
        </div>
      )}
      <div className="flex items-center gap-2">
        <Switch id={id} checked={conciliar} disabled={isPending} onCheckedChange={setConciliar} />
        <Label htmlFor={id}>Marcar como conciliados (vieram do extrato do banco)</Label>
      </div>
      {isPending && <Progress aria-label="Importando" value={(enviadas / importar) * 100} />}
      <AvisoErro erro={error} />
      {error && enviadas > 0 && (
        <p className="text-sm text-muted-foreground">
          {enviadas} lançamentos já foram gravados. Pode importar de novo: eles não se repetem.
        </p>
      )}
      <div className="flex flex-wrap gap-2">
        <Button disabled={importar === 0 || isPending} onClick={() => mutate({ decisoes, conciliar })}>
          {isPending ? 'Importando…' : `Importar ${importar}`}
        </Button>
        <Button variant="outline" disabled={isPending} onClick={aoVoltar}>
          Escolher outro arquivo
        </Button>
      </div>
    </>
  )
}
