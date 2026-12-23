import { useMutation } from '@tanstack/react-query'
import { DownloadIcon } from 'lucide-react'
import { useId, useState } from 'react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Field, FieldDescription, FieldGroup, FieldLabel } from '@/components/ui/field'
import { AvisoErro } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { Seletor } from '@/componentes/Seletor'
import { usePerfil } from '@/features/conta/usePerfil'
import type { Filtros } from '@/features/lancamentos/useLancamentos'
import { administra } from '@/features/membros/papeis'
import { api, exigir } from '@/lib/api'
import { baixar } from '@/lib/baixar'
import { formatarMes, hojeIso, limitesDoMes } from '@/lib/formatos'

type Escopo = 'mes' | 'tudo'
type Formato = 'zip' | 'xlsx' | 'csv'
type Propriedades = { mes: string; filtros: Filtros }

const planilhas = [
  { valor: 'xlsx', rotulo: 'Planilha (XLSX)' },
  { valor: 'csv', rotulo: 'Texto separado (CSV)' },
]
const completa = { valor: 'zip', rotulo: 'Cópia completa (ZIP)' }

function explicar(formato: Formato, escopo: Escopo) {
  if (formato !== 'zip') return 'Só os lançamentos, com os filtros que estão na tela.'
  const conteudo =
    'Leva contas, cartões, faturas, categorias, contatos, tags, metas, transferências programadas, repetições, parcelas e anexos. Para usar em outra instalação, abra Importar e envie o arquivo. Usuários e senhas não vão.'
  return escopo === 'tudo'
    ? conteudo
    : `${conteudo} Dos lançamentos, vão os do mês e as próximas repetições deles; o que já tinha acontecido antes vira saldo inicial das contas.`
}

async function buscar(formato: Formato, escopo: Escopo, { mes, filtros }: Propriedades): Promise<unknown> {
  if (formato === 'zip') {
    return exigir(api.GET('/api/copia', { params: { query: escopo === 'mes' ? limitesDoMes(mes) : {} }, parseAs: 'blob' }))
  }
  const query = escopo === 'mes' ? filtros : { ...filtros, De: undefined, Ate: undefined }
  return exigir(api.GET('/api/lancamentos/exportar', { params: { query: { ...query, formato } }, parseAs: 'blob' }))
}

export function ExportarLancamentos(propriedades: Propriedades) {
  const [aberta, setAberta] = useState(false)
  return (
    <>
      <Button variant="outline" className="print:hidden" onClick={() => setAberta(true)}>
        <DownloadIcon />
        Exportar
      </Button>
      <JanelaEdicao aberta={aberta} aoMudar={setAberta} titulo="Exportar" descricao="Escolha o que vai no arquivo.">
        <Opcoes {...propriedades} aoFechar={() => setAberta(false)} />
      </JanelaEdicao>
    </>
  )
}

function Opcoes({ aoFechar, ...propriedades }: Propriedades & { aoFechar: () => void }) {
  const id = useId()
  const { data: perfil } = usePerfil()
  const administrador = administra(perfil?.espacoAtual?.papel)
  const [escopo, setEscopo] = useState<Escopo>('mes')
  const [formato, setFormato] = useState<Formato>(administrador ? 'zip' : 'xlsx')
  const { mes } = propriedades
  const { mutate, error, isPending } = useMutation({
    mutationFn: async () => {
      const prefixo = formato === 'zip' ? 'financas' : 'lancamentos'
      const sufixo = escopo === 'mes' ? mes : `completo-${hojeIso()}`
      baixar((await buscar(formato, escopo, propriedades)) as Blob, `${prefixo}-${sufixo}.${formato}`)
    },
    onSuccess: () => {
      toast.success('Arquivo exportado')
      aoFechar()
    },
  })
  const imprimir = () => {
    aoFechar()
    window.setTimeout(() => window.print(), 300)
  }

  return (
    <FieldGroup>
      <Field>
        <FieldLabel htmlFor={`${id}-escopo`}>O que exportar</FieldLabel>
        <Seletor
          id={`${id}-escopo`}
          valor={escopo}
          aoMudar={(valor) => setEscopo(valor as Escopo)}
          opcoes={[
            { valor: 'mes', rotulo: `Somente ${formatarMes(mes)}` },
            { valor: 'tudo', rotulo: 'Todos os dados' },
          ]}
        />
      </Field>
      <Field>
        <FieldLabel htmlFor={`${id}-formato`}>Formato</FieldLabel>
        <Seletor
          id={`${id}-formato`}
          valor={formato}
          aoMudar={(valor) => setFormato(valor as Formato)}
          opcoes={administrador ? [completa, ...planilhas] : planilhas}
        />
        <FieldDescription>{explicar(formato, escopo)}</FieldDescription>
      </Field>
      <AvisoErro erro={error} />
      <Button disabled={isPending} onClick={() => mutate()}>
        {isPending ? 'Exportando…' : 'Exportar arquivo'}
      </Button>
      <Button variant="ghost" onClick={imprimir}>
        Imprimir a lista
      </Button>
    </FieldGroup>
  )
}
