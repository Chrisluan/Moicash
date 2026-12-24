import { router } from 'expo-router'
import { Botao } from '@/componentes/Botao'
import { Formulario } from '@/componentes/Formulario'
import { Texto } from '@/componentes/Texto'
import { FormularioEntrada } from '@/features/acesso/FormularioEntrada'
import { useAberta } from '@/sessao/Sessao'

export default function Reentrar() {
  const { salva } = useAberta()
  return (
    <Formulario>
      <Texto cor="textoSuave">Sua sessão venceu. O que você lançou continua guardado neste aparelho e será enviado depois que entrar.</Texto>
      <FormularioEntrada fixo={{ servidor: salva.servidor, email: salva.email }} />
      <Botao titulo="Usar outra conta" variante="contorno" aoTocar={() => router.push('/conta')} />
    </Formulario>
  )
}
