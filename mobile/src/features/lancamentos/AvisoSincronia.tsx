import { router } from 'expo-router'
import { Faixa } from '@/componentes/Faixa'
import { useEstado } from '@/features/lancamentos/useDados'
import { mensagemDe } from '@/lib/api'
import { useSessao } from '@/sessao/Sessao'

export function AvisoSincronia() {
  const { sincronia, precisaEntrar, sincronizarAgora } = useSessao()
  const estado = useEstado()
  const pendentes = estado?.pendentes ?? 0
  const atencao = estado?.atencao ?? 0
  const paraEnviar = pendentes > 0 ? ` ${pendentes} para enviar.` : ''

  const aviso = precisaEntrar
    ? { texto: `Entre novamente para sincronizar.${paraEnviar}`, aoTocar: () => router.push('/reentrar') }
    : atencao > 0
      ? { texto: `${atencao} ${atencao === 1 ? 'precisa' : 'precisam'} da sua atenção. Toque para ver.`, aoTocar: () => router.push('/pendencias') }
      : sincronia.sincronizando
        ? pendentes > 0
          ? { texto: 'Sincronizando…', aoTocar: () => undefined }
          : null
        : sincronia.erro
          ? { texto: `${mensagemDe(sincronia.erro)}.${paraEnviar}`, aoTocar: sincronizarAgora }
          : null
  if (!aviso) return null

  return <Faixa texto={aviso.texto} aoTocar={aviso.aoTocar} erro={atencao > 0 && !precisaEntrar} />
}
