import { useMutation } from '@tanstack/react-query'
import { Alert } from 'react-native'
import { Confirmacao } from '@/componentes/Confirmacao'
import { useEstado } from '@/features/lancamentos/useDados'
import { mensagemDe } from '@/lib/api'
import { useSessao } from '@/sessao/Sessao'

export function ConfirmarSaida({ aberta, aoFechar }: { aberta: boolean; aoFechar: () => void }) {
  const { sair } = useSessao()
  const estado = useEstado()
  const { mutate } = useMutation({ mutationFn: sair, onError: (erro) => Alert.alert('Não foi possível sair', mensagemDe(erro)) })
  const naoEnviados = (estado?.pendentes ?? 0) + (estado?.atencao ?? 0)

  return (
    <Confirmacao
      aberta={aberta}
      titulo={naoEnviados > 0 ? 'Sair e perder o que não foi enviado?' : 'Sair deste aparelho?'}
      descricao={
        naoEnviados > 0
          ? `${naoEnviados} ${naoEnviados === 1 ? 'item ainda não chegou' : 'itens ainda não chegaram'} ao servidor e ${naoEnviados === 1 ? 'será apagado' : 'serão apagados'} daqui.`
          : 'Os dados são apagados deste aparelho e continuam no servidor.'
      }
      confirmar="Sair"
      aoCancelar={aoFechar}
      aoConfirmar={() => {
        aoFechar()
        mutate()
      }}
    />
  )
}
