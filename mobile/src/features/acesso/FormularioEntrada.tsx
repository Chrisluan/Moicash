import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import { Botao } from '@/componentes/Botao'
import { Campo } from '@/componentes/Campo'
import { Texto } from '@/componentes/Texto'
import { ErroApi, mensagemDe } from '@/lib/api'
import { normalizarServidor } from '@/lib/servidor'
import { useSessao } from '@/sessao/Sessao'

type Propriedades = { fixo?: { servidor: string; email: string } }

export function FormularioEntrada({ fixo }: Propriedades) {
  const { entrar } = useSessao()
  const [servidor, setServidor] = useState(fixo?.servidor ?? process.env.EXPO_PUBLIC_SERVIDOR ?? '')
  const [email, setEmail] = useState(fixo?.email ?? '')
  const [senha, setSenha] = useState('')
  const [codigoMfa, setCodigoMfa] = useState('')
  const [pedirCodigo, setPedirCodigo] = useState(false)
  const endereco = normalizarServidor(servidor)
  const { mutate, error, isPending } = useMutation({
    mutationFn: () => entrar({ servidor: endereco!, email: email.trim(), senha, codigoMfa: codigoMfa.trim() || undefined }),
    onError: (erro) => {
      if (erro instanceof ErroApi && erro.codigo === 'mfa_necessario') setPedirCodigo(true)
    },
  })

  return (
    <>
      <Campo
        rotulo="Endereço do servidor"
        placeholder="financas.seudominio.com"
        inputMode="url"
        autoCapitalize="none"
        autoCorrect={false}
        editable={!fixo}
        value={servidor}
        onChangeText={setServidor}
        ajuda={fixo ? undefined : 'O mesmo endereço que você abre no navegador.'}
        erro={servidor && !endereco ? 'Informe um endereço seguro (https), sem caminho' : undefined}
      />
      <Campo
        rotulo="E-mail"
        inputMode="email"
        autoCapitalize="none"
        autoComplete="email"
        autoCorrect={false}
        editable={!fixo}
        value={email}
        onChangeText={setEmail}
      />
      <Campo rotulo="Senha" secureTextEntry autoCapitalize="none" autoComplete="current-password" value={senha} onChangeText={setSenha} />
      {pedirCodigo && (
        <Campo rotulo="Código do autenticador" autoCapitalize="none" autoComplete="one-time-code" value={codigoMfa} onChangeText={setCodigoMfa} />
      )}
      {error && (
        <Texto cor="erro" accessibilityRole="alert">
          {mensagemDe(error)}
        </Texto>
      )}
      <Botao titulo="Entrar" ocupado={isPending} desativado={!endereco || !email || !senha} aoTocar={() => mutate()} />
    </>
  )
}
