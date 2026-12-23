import { router } from 'expo-router'
import { Pressable, StyleSheet } from 'react-native'
import { Texto } from '@/componentes/Texto'
import { useEstado } from '@/features/lancamentos/useDados'
import { mensagemDe } from '@/lib/api'
import { useTema } from '@/lib/tema'
import { useSessao } from '@/sessao/Sessao'

export function AvisoSincronia() {
  const { cores } = useTema()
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

  return (
    <Pressable accessibilityRole="button" onPress={aviso.aoTocar} style={[estilos.faixa, { backgroundColor: cores.suave }]}>
      <Texto tamanho="pequeno" forte cor={atencao > 0 && !precisaEntrar ? 'erro' : 'texto'} accessibilityLiveRegion="polite">
        {aviso.texto}
      </Texto>
    </Pressable>
  )
}

const estilos = StyleSheet.create({ faixa: { borderRadius: 10, padding: 12 } })
