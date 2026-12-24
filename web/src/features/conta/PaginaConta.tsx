import type { ReactNode } from 'react'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Carregando } from '@/componentes/Estados'
import { Lembretes } from '@/features/avisos/Lembretes'
import { DadosPessoais } from '@/features/conta/DadosPessoais'
import { ExcluirConta } from '@/features/conta/ExcluirConta'
import { PlanoAtual } from '@/features/conta/PlanoAtual'
import { SessoesAtivas } from '@/features/conta/SessoesAtivas'
import { TrocarSenha } from '@/features/conta/TrocarSenha'
import { usePerfil } from '@/features/conta/usePerfil'
import { VerificacaoDuasEtapas } from '@/features/conta/VerificacaoDuasEtapas'

export function PaginaConta() {
  const { data: perfil } = usePerfil()
  if (!perfil) return <Carregando />

  return (
    <div className="flex w-full max-w-2xl flex-col gap-4">
      <h1 className="text-2xl font-semibold tracking-tight">Minha conta</h1>
      <Secao titulo="Dados">
        <DadosPessoais perfil={perfil} />
      </Secao>
      {perfil.espacoAtual && (
        <>
          <Secao titulo="Plano">
            <PlanoAtual />
          </Secao>
          <Secao titulo="Lembretes">
            <Lembretes />
          </Secao>
        </>
      )}
      <Secao titulo="Verificação em duas etapas">
        <VerificacaoDuasEtapas ativa={perfil.mfaAtivo} />
      </Secao>
      <Secao titulo="Senha">
        <TrocarSenha />
      </Secao>
      <Secao titulo="Sessões ativas">
        <SessoesAtivas />
      </Secao>
      <Secao titulo="Excluir conta">
        <ExcluirConta mfaAtivo={perfil.mfaAtivo} />
      </Secao>
    </div>
  )
}

function Secao({ titulo, children }: { titulo: string; children: ReactNode }) {
  return (
    <Card>
      <CardHeader>
        <CardTitle>
          <h2>{titulo}</h2>
        </CardTitle>
      </CardHeader>
      <CardContent>{children}</CardContent>
    </Card>
  )
}
