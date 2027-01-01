import { SlidersHorizontalIcon } from 'lucide-react'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Carregando, Falha, Vazio } from '@/componentes/Estados'
import { JanelaEdicao } from '@/componentes/JanelaEdicao'
import { type Quadro, usePreferencias } from '@/features/avisos/usePreferencias'
import { useCadastro } from '@/features/cadastros/recursos'
import { usePerfil } from '@/features/conta/usePerfil'
import { ConfigurarPainel } from '@/features/inicio/ConfigurarPainel'
import { CartaoQuadro } from '@/features/inicio/CartaoQuadro'
import { DisponivelParaGastar } from '@/features/inicio/DisponivelParaGastar'
import { FluxoDoMes } from '@/features/inicio/FluxoDoMes'
import { quadros } from '@/features/inicio/quadros'
import { SeletorPeriodo } from '@/features/inicio/SeletorPeriodo'
import { type Periodo, usePeriodo } from '@/features/inicio/usePeriodo'

export function PaginaInicio() {
  const { data: perfil } = usePerfil()
  if (perfil?.espacoAtual) return <Painel />
  return (
    <>
      <h1 className="text-2xl font-semibold tracking-tight">Visão geral</h1>
      <Vazio titulo="Selecione um espaço" descricao="Escolha ou crie um espaço no menu lateral para continuar." />
    </>
  )
}

function Painel() {
  const [configurando, setConfigurando] = useState(false)
  const { data: preferencias } = usePreferencias()
  const fechar = () => setConfigurando(false)
  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold tracking-tight">Visão geral</h1>
        {preferencias && (
          <Button variant="outline" onClick={() => setConfigurando(true)}>
            <SlidersHorizontalIcon />
            Personalizar
          </Button>
        )}
      </div>
      <Conteudo />
      {preferencias && (
        <JanelaEdicao
          aberta={configurando}
          aoMudar={fechar}
          titulo="Personalizar visão geral"
          descricao="Escolha os quadros e a ordem em que aparecem."
        >
          <ConfigurarPainel preferencias={preferencias} aoSalvar={fechar} />
        </JanelaEdicao>
      )}
    </>
  )
}

function Conteudo() {
  const { periodo } = usePeriodo()
  const { data: perfil } = usePerfil()
  const { data: preferencias, error: erroPreferencias, refetch: lerPreferencias } = usePreferencias()
  const { data: contas, error: erroContas, refetch: lerContas } = useCadastro('contas')
  const erro = erroPreferencias ?? erroContas
  if (erro) return <Falha erro={erro} aoTentar={() => void Promise.all([lerPreferencias(), lerContas()])} />
  if (!preferencias || !contas) return <Carregando />
  if (contas.length === 0) {
    return <Vazio titulo="Nenhum dado por aqui" descricao="Cadastre uma conta e lance receitas e despesas para ver seus números." />
  }

  const visiveis = preferencias.painel.filter((quadro) =>
    quadros[quadro].modulos.some((modulo) => (perfil?.acessos[modulo] ?? 'nenhum') !== 'nenhum'),
  )
  const comRelatorios = (perfil?.acessos.relatorios ?? 'nenhum') !== 'nenhum'
  return (
    <>
      {comRelatorios && <DisponivelParaGastar />}
      <SeletorPeriodo />
      {periodo.de > periodo.ate ? (
        <Vazio titulo="Período inválido" descricao="A data inicial precisa ser anterior à final." />
      ) : (
        <Quadros visiveis={visiveis} comFluxo={comRelatorios} periodo={periodo} />
      )}
    </>
  )
}

type PropriedadesQuadros = { visiveis: Quadro[]; comFluxo: boolean; periodo: Periodo }

function Quadros({ visiveis, comFluxo, periodo }: PropriedadesQuadros) {
  return (
    <>
      {comFluxo && <FluxoDoMes {...periodo} />}
      {visiveis.length === 0 ? (
        <Vazio titulo="Nenhum quadro visível" descricao="Use Personalizar para escolher o que aparece aqui." />
      ) : (
        <div className="gap-4 lg:columns-2">
          {visiveis.map((quadro) => (
            <CartaoQuadro key={quadro} quadro={quadro} periodo={periodo} />
          ))}
        </div>
      )}
    </>
  )
}
