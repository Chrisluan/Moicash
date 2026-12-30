import { Dinheiro } from '@/componentes/Dinheiro'
import { Badge } from '@/components/ui/badge'
import { Seletor } from '@/componentes/Seletor'
import { opcoesCategoria } from '@/features/cadastros/opcoes'
import type { Resumo } from '@/features/cadastros/recursos'
import type { Decisao, Escolha, Linha } from '@/features/importacao/useImportacao'
import { formatarData } from '@/lib/formatos'

const situacoes: Record<Linha['situacao'], { rotulo: string; variante: 'default' | 'secondary' | 'outline' | 'destructive' }> = {
  nova: { rotulo: 'Novo', variante: 'default' },
  casada: { rotulo: 'Já lançado', variante: 'secondary' },
  repetida: { rotulo: 'Já importado', variante: 'outline' },
  invalida: { rotulo: 'Com problema', variante: 'destructive' },
}

const rotulos: Record<Escolha, string> = { criar: 'Criar novo', casar: 'Ligar ao existente', ignorar: 'Ignorar' }

type Propriedades = {
  decisao: Decisao
  conta: { nome: string; moeda: string } | undefined
  categorias: Resumo<'categorias'>[] | undefined
  desativada: boolean
  aoMudar: (mudanca: { escolha?: Escolha; categoriaId?: string | null }) => void
}

export function LinhaRevisao({ decisao, conta, categorias, desativada, aoMudar }: Propriedades) {
  const { linha, escolha, categoriaId } = decisao
  const { situacao, data, descricao, valorCentavos, avisos, dados, casamento, numero } = linha
  const { rotulo, variante } = situacoes[situacao]
  const podeEscolher = dados !== null && situacao !== 'repetida'
  const escolhas: Escolha[] = casamento ? ['casar', 'criar', 'ignorar'] : ['criar', 'ignorar']
  const unico = dados?.itens.length === 1 ? dados.itens[0] : undefined
  const comCategoria = podeEscolher && escolha === 'criar' && unico && unico.tipo !== 'transferencia'

  return (
    <li className="flex flex-col gap-2 p-3">
      <div className="flex items-start justify-between gap-2">
        <div className="min-w-0">
          <p className="font-medium wrap-anywhere">{descricao || `Linha ${numero}`}</p>
          <p className="text-sm text-muted-foreground">
            {[data && formatarData(data), conta?.nome, dados && !dados.dataEfetiva && 'A confirmar'].filter(Boolean).join(' · ')}
          </p>
        </div>
        <div className="flex shrink-0 flex-col items-end gap-1">
          {valorCentavos !== null && (
            <span className="font-medium whitespace-nowrap tabular-nums">
              <Dinheiro centavos={valorCentavos} moeda={conta?.moeda} comSinal />
            </span>
          )}
          <Badge variant={variante}>{rotulo}</Badge>
        </div>
      </div>
      {casamento && escolha === 'casar' && (
        <p className="text-sm text-muted-foreground">
          Liga a “{casamento.descricao}”, de {formatarData(casamento.data)}
          {!casamento.confirmado && dados?.dataEfetiva && ', e confirma'}
        </p>
      )}
      {avisos.map((aviso) => (
        <p key={aviso} className={situacao === 'invalida' ? 'text-sm text-destructive' : 'text-sm text-muted-foreground'}>
          {aviso}
        </p>
      ))}
      {podeEscolher && (
        <fieldset disabled={desativada} className="grid gap-2 sm:grid-cols-2">
          <Seletor
            rotulo={`Ação para ${descricao}, linha ${numero}`}
            valor={escolha}
            aoMudar={(valor) => aoMudar({ escolha: valor as Escolha })}
            opcoes={escolhas.map((valor) => ({ valor, rotulo: rotulos[valor] }))}
          />
          {comCategoria && (
            <Seletor
              rotulo={`Categoria de ${descricao}, linha ${numero}`}
              valor={categoriaId ?? ''}
              aoMudar={(valor) => aoMudar({ categoriaId: valor || null })}
              opcoes={opcoesCategoria(categorias, unico.tipo, [categoriaId ?? ''])}
              vazio="Sem categoria"
            />
          )}
        </fieldset>
      )}
    </li>
  )
}
