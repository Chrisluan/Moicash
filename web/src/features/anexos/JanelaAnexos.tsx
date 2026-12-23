import { useMutation } from '@tanstack/react-query'
import { DownloadIcon, Trash2Icon } from 'lucide-react'
import { useId } from 'react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Field, FieldDescription, FieldLabel } from '@/components/ui/field'
import { Input } from '@/components/ui/input'
import { AvisoErro, Vazio } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { useInvalidarFinancas } from '@/features/cadastros/recursos'
import type { Lancamento } from '@/features/lancamentos/useLancamentos'
import { api, ErroApi, type Esquemas, exigir, mensagemDe } from '@/lib/api'
import { baixar } from '@/lib/baixar'

type Anexo = Esquemas['AnexoResumo']
type Propriedades = { lancamento: Lancamento; podeEditar: boolean; aoFechar: () => void }

const TAMANHO_MAXIMO = 10 * 1024 * 1024
const tamanho = new Intl.NumberFormat('pt-BR', { maximumFractionDigits: 1 })

export function JanelaAnexos({ lancamento, podeEditar, aoFechar }: Propriedades) {
  const { anexos, descricao } = lancamento
  return (
    <JanelaEdicao aberta aoMudar={aoFechar} titulo="Anexos" descricao={descricao}>
      {anexos.length === 0 ? (
        <Vazio titulo="Nenhum anexo" descricao="Guarde aqui recibos, notas e comprovantes." />
      ) : (
        <ul className="divide-y rounded-xl border">
          {anexos.map((anexo) => (
            <Item key={anexo.id} anexo={anexo} podeEditar={podeEditar} />
          ))}
        </ul>
      )}
      {podeEditar && <Envio lancamentoId={lancamento.id} />}
    </JanelaEdicao>
  )
}

function Item({ anexo, podeEditar }: { anexo: Anexo; podeEditar: boolean }) {
  const invalidar = useInvalidarFinancas()
  const params = { path: { id: anexo.id } }
  const aoFalhar = (erro: unknown) => toast.error(mensagemDe(erro))
  const { mutate: abrir, isPending: abrindo } = useMutation({
    mutationFn: async () => {
      const conteudo: unknown = await exigir(api.GET('/api/anexos/{id}', { params, parseAs: 'blob' }))
      baixar(conteudo as Blob, anexo.nome)
    },
    onError: aoFalhar,
  })
  const { mutate: excluir, isPending: excluindo } = useMutation({
    mutationFn: () => exigir(api.DELETE('/api/anexos/{id}', { params })),
    onSuccess: invalidar,
    onError: aoFalhar,
  })

  return (
    <li className="flex items-center gap-1 p-2 pl-3">
      <div className="min-w-0 flex-1">
        <p className="truncate font-medium">{anexo.nome}</p>
        <p className="text-sm text-muted-foreground">{tamanho.format(Math.max(anexo.tamanhoBytes / 1024, 0.1))} KB</p>
      </div>
      <Button variant="ghost" size="icon" aria-label={`Baixar ${anexo.nome}`} disabled={abrindo} onClick={() => abrir()}>
        <DownloadIcon />
      </Button>
      {podeEditar && (
        <Button variant="ghost" size="icon" aria-label={`Excluir ${anexo.nome}`} disabled={excluindo} onClick={() => excluir()}>
          <Trash2Icon />
        </Button>
      )}
    </li>
  )
}

function Envio({ lancamentoId }: { lancamentoId: string }) {
  const id = useId()
  const invalidar = useInvalidarFinancas()
  const { mutate, error, isPending } = useMutation({
    mutationFn: async (arquivo: File) => {
      if (arquivo.size > TAMANHO_MAXIMO) throw new ErroApi(400, 'tamanho_invalido', 'Envie um arquivo de até 10 MB')
      const corpo = new FormData()
      corpo.append('arquivo', arquivo)
      return exigir(
        api.POST('/api/lancamentos/{id}/anexos', {
          params: { path: { id: lancamentoId } },
          body: { arquivo: arquivo.name },
          bodySerializer: () => corpo,
        }),
      )
    },
    onSuccess: async () => {
      toast.success('Anexo enviado')
      await invalidar()
    },
  })

  return (
    <Field>
      <FieldLabel htmlFor={id}>Enviar arquivo</FieldLabel>
      <Input
        id={id}
        type="file"
        accept="application/pdf,image/png,image/jpeg,image/webp"
        disabled={isPending}
        onChange={({ target }) => {
          const arquivo = target.files?.[0]
          if (arquivo) mutate(arquivo)
          target.value = ''
        }}
      />
      <FieldDescription>{isPending ? 'Enviando…' : 'PDF, PNG, JPEG ou WebP de até 10 MB'}</FieldDescription>
      <AvisoErro erro={error} />
    </Field>
  )
}
