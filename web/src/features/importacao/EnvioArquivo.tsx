import { useMutation } from '@tanstack/react-query'
import { DownloadIcon } from 'lucide-react'
import { useId, useState } from 'react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Field, FieldDescription, FieldLabel } from '@/components/ui/field'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Switch } from '@/components/ui/switch'
import { AvisoErro } from '@/componentes/Estados'
import { Seletor } from '@/componentes/Seletor'
import { opcoesDe } from '@/features/cadastros/opcoes'
import { useCadastro } from '@/features/cadastros/recursos'
import { type Linha, type ResultadoCopia, usePrevia, useRestaurar } from '@/features/importacao/useImportacao'
import { api, exigir, mensagemDe } from '@/lib/api'
import { baixar } from '@/lib/baixar'

type Propriedades = { aoLer: (linhas: Linha[], doBanco: boolean) => void; aoRestaurar: (resultado: ResultadoCopia) => void }

export function EnvioArquivo({ aoLer, aoRestaurar }: Propriedades) {
  const id = useId()
  const [arquivo, setArquivo] = useState<File>()
  const [contaId, setContaId] = useState('')
  const [inverter, setInverter] = useState(false)
  const { data: contas } = useCadastro('contas')
  const { data: cartoes } = useCadastro('cartoes')
  const previa = usePrevia((linhas) => aoLer(linhas, /\.(ofx|ofc|qif|pdf)$/i.test(arquivo?.name ?? '')))
  const restauracao = useRestaurar(aoRestaurar)
  const ehCopia = arquivo?.name.toLowerCase().endsWith('.zip') === true
  const { error, isPending } = ehCopia ? restauracao : previa
  const { mutate: baixarModelo, isPending: baixando } = useMutation({
    mutationFn: async () => {
      const conteudo: unknown = await exigir(api.GET('/api/importacoes/modelo', { parseAs: 'blob' }))
      baixar(conteudo as Blob, 'modelo-de-importacao.xlsx')
    },
    onError: (erro) => toast.error(mensagemDe(erro)),
  })
  const opcoes = [...opcoesDe(contas), ...opcoesDe(cartoes)]
  const semRepetir = opcoes.filter(({ valor }, posicao) => opcoes.findIndex((opcao) => opcao.valor === valor) === posicao)

  return (
    <form
      className="flex max-w-xl flex-col gap-4"
      onSubmit={(evento) => {
        evento.preventDefault()
        if (!arquivo) return
        if (ehCopia) restauracao.mutate(arquivo)
        else previa.mutate({ arquivo, contaId, inverter })
      }}
    >
      <Field>
        <FieldLabel htmlFor={`${id}-arquivo`}>Arquivo</FieldLabel>
        <Input
          id={`${id}-arquivo`}
          type="file"
          accept=".ofx,.ofc,.csv,.txt,.xlsx,.qif,.pdf,.zip"
          onChange={({ target }) => setArquivo(target.files?.[0])}
        />
        <FieldDescription>
          Extrato do banco em OFX, OFC, QIF ou PDF, ou planilha CSV ou XLSX, até 5 MB e 2.000 lançamentos. A cópia completa (ZIP) de
          Exportar também serve.
        </FieldDescription>
      </Field>
      {ehCopia ? (
        <p className="text-sm text-muted-foreground">
          A cópia completa traz contas, cartões, categorias, metas, repetições e lançamentos de uma vez. Cadastros com o mesmo nome são
          aproveitados, lançamentos que já existem aqui não mudam e nada é apagado. Só o dono ou um administrador pode importar.
        </p>
      ) : (
        <>
          <Field>
            <FieldLabel htmlFor={`${id}-conta`}>Conta</FieldLabel>
            <Seletor id={`${id}-conta`} valor={contaId} aoMudar={setContaId} opcoes={semRepetir} vazio="Usar a conta do arquivo" />
            <FieldDescription>Extrato de banco precisa de uma conta. Planilha com a coluna Conta dispensa.</FieldDescription>
          </Field>
          <div className="flex items-center gap-2">
            <Switch id={`${id}-inverter`} checked={inverter} onCheckedChange={setInverter} />
            <Label htmlFor={`${id}-inverter`}>Inverter sinais (fatura em que a compra vem positiva)</Label>
          </div>
        </>
      )}
      <AvisoErro erro={error} />
      <div className="flex flex-wrap gap-2">
        <Button type="submit" disabled={!arquivo || isPending}>
          {ehCopia ? (isPending ? 'Importando…' : 'Importar cópia completa') : isPending ? 'Lendo…' : 'Conferir arquivo'}
        </Button>
        <Button type="button" variant="outline" disabled={baixando} onClick={() => baixarModelo()}>
          <DownloadIcon />
          Baixar planilha modelo
        </Button>
      </div>
    </form>
  )
}
