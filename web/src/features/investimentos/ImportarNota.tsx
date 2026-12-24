import { useMutation } from '@tanstack/react-query'
import { useId, useState } from 'react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Field, FieldDescription, FieldLabel } from '@/components/ui/field'
import { Input } from '@/components/ui/input'
import { AvisoErro } from '@/componentes/Estados'
import { Seletor } from '@/componentes/Seletor'
import { type Resumo, useInvalidarFinancas } from '@/features/cadastros/recursos'
import { formatarNumero, rotulosTipo } from '@/features/investimentos/classes'
import { api, ErroApi, type Esquemas, exigir } from '@/lib/api'
import { formatarData, formatarMoeda } from '@/lib/formatos'

const TAMANHO_MAXIMO = 5 * 1024 * 1024

type Linha = Esquemas['LinhaNota']
type Propriedades = { ativos: Resumo<'ativos'>[]; aoFechar: () => void }

export function ImportarNota({ ativos, aoFechar }: Propriedades) {
  const id = useId()
  const [arquivo, setArquivo] = useState<File>()
  const { mutate, data, error, isPending, reset } = useMutation({
    mutationFn: async (nota: File) => {
      if (nota.size > TAMANHO_MAXIMO) throw new ErroApi(400, 'tamanho_invalido', 'Envie um arquivo de até 5 MB')
      const formulario = new FormData()
      formulario.append('arquivo', nota)
      return exigir(
        api.POST('/api/investimentos/notas/previa', { body: { arquivo: nota.name }, bodySerializer: () => formulario }),
      )
    },
  })
  if (data) return <Conferencia linhas={data.linhas} ativos={ativos} aoVoltar={reset} aoTerminar={aoFechar} />

  return (
    <form
      className="flex max-w-xl flex-col gap-4"
      onSubmit={(evento) => {
        evento.preventDefault()
        if (arquivo) mutate(arquivo)
      }}
    >
      <Field>
        <FieldLabel htmlFor={id}>Nota de corretagem ou planilha</FieldLabel>
        <Input id={id} type="file" accept=".pdf,.csv,.txt,.xlsx" onChange={({ target }) => setArquivo(target.files?.[0])} />
        <FieldDescription>
          Nota em PDF sem senha, ou planilha com Data, Código, Tipo, Quantidade e Valor, como a que sai de Exportar. Nada é gravado antes da
          sua conferência.
        </FieldDescription>
      </Field>
      <AvisoErro erro={error} />
      <div className="flex flex-wrap gap-2">
        <Button type="submit" disabled={!arquivo || isPending}>
          {isPending ? 'Lendo…' : 'Conferir arquivo'}
        </Button>
        <Button type="button" variant="outline" onClick={aoFechar}>
          Voltar
        </Button>
      </div>
    </form>
  )
}

type Escolha = { incluir: boolean; ativoId: string }

function Conferencia({ linhas, ativos, aoVoltar, aoTerminar }: { linhas: Linha[]; ativos: Propriedades['ativos']; aoVoltar: () => void; aoTerminar: () => void }) {
  const invalidar = useInvalidarFinancas()
  const [escolhas, setEscolhas] = useState<Record<number, Escolha>>(() =>
    Object.fromEntries(linhas.map(({ linha, ativoId, jaExiste }) => [linha, { incluir: !jaExiste, ativoId: ativoId ?? '' }])),
  )
  const incluidas = linhas.filter(({ linha }) => escolhas[linha].incluir)
  const pendentes = incluidas.filter(({ linha }) => escolhas[linha].ativoId === '').length
  const { mutate, error, isPending } = useMutation({
    mutationFn: () =>
      exigir(
        api.POST('/api/operacoes/lote', {
          body: {
            operacoes: incluidas.map(({ linha, tipo, data, quantidade, valorCentavos, custosCentavos, impostoRetidoCentavos, cambio, instituicao }) => ({
              ativoId: escolhas[linha].ativoId,
              tipo,
              data,
              quantidade,
              valorCentavos,
              custosCentavos,
              impostoRetidoCentavos,
              cambio,
              instituicao,
            })),
          },
        }),
      ),
    onSuccess: async ({ criadas }) => {
      toast.success(`${criadas} ${criadas === 1 ? 'operação importada' : 'operações importadas'}`)
      aoTerminar()
      await invalidar()
    },
  })
  const escolher = (alvo: Linha, ativoId: string) =>
    setEscolhas((atuais) => ({
      ...atuais,
      ...Object.fromEntries(
        linhas
          .filter(({ linha, titulo }) => linha === alvo.linha || (titulo === alvo.titulo && atuais[linha].ativoId === ''))
          .map(({ linha }) => [linha, { ...atuais[linha], ativoId }]),
      ),
    }))

  return (
    <>
      <p className="text-sm text-muted-foreground">
        Confira datas, quantidades e valores com a nota. Taxas e imposto da nota foram divididos pelo valor de cada negócio.
      </p>
      <ul className="divide-y rounded-xl border">
        {linhas.map((linha) => (
          <li key={linha.linha} className="flex flex-col gap-2 p-3 sm:flex-row sm:items-center">
            <div className="flex min-w-0 flex-1 items-start gap-3">
              <Checkbox
                aria-label={`Importar linha ${linha.linha}`}
                checked={escolhas[linha.linha].incluir}
                onCheckedChange={(marcado) =>
                  setEscolhas((atuais) => ({ ...atuais, [linha.linha]: { ...atuais[linha.linha], incluir: marcado === true } }))
                }
              />
              <div className="min-w-0">
                <p className="font-medium">
                  {rotulosTipo[linha.tipo]} · {linha.titulo}
                </p>
                <p className="text-sm text-muted-foreground">
                  {formatarData(linha.data)} · {formatarNumero(linha.quantidade)} por {formatarMoeda(linha.valorCentavos)} · taxas{' '}
                  {formatarMoeda(linha.custosCentavos)}
                  {linha.impostoRetidoCentavos > 0 && ` · imposto ${formatarMoeda(linha.impostoRetidoCentavos)}`}
                  {linha.jaExiste && ' · já registrada'}
                </p>
              </div>
            </div>
            <div className="sm:w-56">
              <Seletor
                rotulo={`Investimento da linha ${linha.linha}`}
                valor={escolhas[linha.linha].ativoId}
                aoMudar={(ativoId) => escolher(linha, ativoId)}
                opcoes={ativos.map(({ id, nome, codigo }) => ({ valor: id, rotulo: codigo ?? nome }))}
                vazio="Escolha o investimento"
              />
            </div>
          </li>
        ))}
      </ul>
      {pendentes > 0 && (
        <p className="text-sm text-muted-foreground">
          {pendentes === 1 ? 'Falta escolher o investimento de 1 linha.' : `Falta escolher o investimento de ${pendentes} linhas.`} Se ele não
          aparece, adicione em Carteira.
        </p>
      )}
      <AvisoErro erro={error} />
      <div className="flex flex-wrap gap-2">
        <Button disabled={incluidas.length === 0 || pendentes > 0 || isPending} onClick={() => mutate()}>
          Importar {incluidas.length} {incluidas.length === 1 ? 'operação' : 'operações'}
        </Button>
        <Button variant="outline" onClick={aoVoltar}>
          Escolher outro arquivo
        </Button>
      </div>
    </>
  )
}
