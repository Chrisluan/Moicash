import { useMutation, useQuery } from '@tanstack/react-query'
import { router } from 'expo-router'
import { useState } from 'react'
import { Botao } from '@/componentes/Botao'
import { Confirmacao } from '@/componentes/Confirmacao'
import { Formulario } from '@/componentes/Formulario'
import { Seletor } from '@/componentes/Seletor'
import { Texto } from '@/componentes/Texto'
import { useEstado } from '@/features/lancamentos/useDados'
import { type Esquemas, mensagemDe } from '@/lib/api'
import { formatarDataHora } from '@/lib/formatos'
import { useAberta, useSessao } from '@/sessao/Sessao'

export default function Conta() {
  const { salva, pedir } = useAberta()
  const { sincronia, precisaEntrar, sincronizarAgora, trocarEspaco, sair } = useSessao()
  const estado = useEstado()
  const [saindo, setSaindo] = useState(false)
  const encerrar = useMutation({ mutationFn: sair })
  const trocar = useMutation({ mutationFn: trocarEspaco })
  const { data: perfil } = useQuery({
    queryKey: ['perfil'],
    queryFn: () => pedir<Esquemas['Perfil']>('GET', '/api/eu'),
    enabled: !precisaEntrar,
  })
  const espacos = perfil?.espacos ?? []
  const naoEnviados = (estado?.pendentes ?? 0) + (estado?.atencao ?? 0)

  return (
    <Formulario>
      <Texto forte>{salva.email}</Texto>
      <Texto cor="textoSuave">{salva.servidor}</Texto>
      {espacos.length > 1 && naoEnviados > 0 && <Texto cor="textoSuave">Para trocar de espaço, envie antes o que falta.</Texto>}
      {espacos.length > 1 && naoEnviados === 0 && (
        <Seletor
          rotulo="Espaço"
          valor={salva.tenantId}
          opcoes={espacos.map(({ id, nome }) => ({ valor: id, rotulo: nome }))}
          aoMudar={(id) => id !== salva.tenantId && trocar.mutate(espacos.find((espaco) => espaco.id === id)!)}
          ajuda="Cada espaço fica guardado separado neste aparelho."
        />
      )}
      <Texto>
        {estado?.sincronizadoEm ? `Sincronizado em ${formatarDataHora(estado.sincronizadoEm)}.` : 'Ainda não sincronizado.'}
        {naoEnviados > 0 ? ` ${naoEnviados} para enviar.` : ''}
      </Texto>
      {sincronia.erro ? <Texto cor="erro">{mensagemDe(sincronia.erro)}</Texto> : null}
      {precisaEntrar ? (
        <Botao titulo="Entrar novamente" aoTocar={() => router.push('/reentrar')} />
      ) : (
        <Botao titulo="Sincronizar agora" ocupado={sincronia.sincronizando} aoTocar={sincronizarAgora} />
      )}
      {naoEnviados > 0 && <Botao titulo="Ver o que falta enviar" variante="contorno" aoTocar={() => router.push('/pendencias')} />}
      {(encerrar.error ?? trocar.error) && <Texto cor="erro">{(encerrar.error ?? trocar.error)!.message}</Texto>}
      <Botao titulo="Sair" variante="perigo" ocupado={encerrar.isPending} aoTocar={() => setSaindo(true)} />
      <Confirmacao
        aberta={saindo}
        titulo={naoEnviados > 0 ? 'Sair e perder o que não foi enviado?' : 'Sair deste aparelho?'}
        descricao={
          naoEnviados > 0
            ? `${naoEnviados} ${naoEnviados === 1 ? 'lançamento ainda não chegou' : 'lançamentos ainda não chegaram'} ao servidor e ${naoEnviados === 1 ? 'será apagado' : 'serão apagados'} daqui.`
            : 'Os dados são apagados deste aparelho e continuam no servidor.'
        }
        confirmar="Sair"
        aoCancelar={() => setSaindo(false)}
        aoConfirmar={() => {
          setSaindo(false)
          encerrar.mutate()
        }}
      />
    </Formulario>
  )
}
