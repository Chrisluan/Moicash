import { useQueryClient } from '@tanstack/react-query'
import { addNetworkStateListener } from 'expo-network'
import type { SQLiteDatabase } from 'expo-sqlite'
import { createContext, type ReactNode, useCallback, useContext, useEffect, useMemo, useRef, useState } from 'react'
import { AppState } from 'react-native'
import { abrirBanco, apagarBanco } from '@/dados/abrir'
import { sincronizar } from '@/dados/sincronizar'
import { chamar, criarCliente, ErroApi, type Esquemas, type Pedir } from '@/lib/api'
import { cofre } from '@/sessao/cofre'
import { criarMotor, type EstadoSincronia } from '@/sessao/motor'

type Salva = {
  servidor: string
  email: string
  usuarioId: string
  tenantId: string
  nomeEspaco: string
  guardados: string[]
  refresh: string
}
type Aberta = { salva: Salva; banco: SQLiteDatabase; pedir: Pedir }
type Entrada = { servidor: string; email: string; senha: string; codigoMfa?: string }
type Motor = ReturnType<typeof criarMotor>

type Contexto = {
  carregando: boolean
  falha: unknown
  aberta: Aberta | null
  sincronia: EstadoSincronia
  precisaEntrar: boolean
  sincronizarAgora: () => void
  entrar: (entrada: Entrada) => Promise<void>
  trocarEspaco: (espaco: { id: string; nome: string }) => Promise<void>
  sair: () => Promise<void>
}

const NOME_SESSAO = 'financas.sessao'
const parada: EstadoSincronia = { sincronizando: false, erro: null }
const ContextoSessao = createContext<Contexto | null>(null)

export function useSessao() {
  return useContext(ContextoSessao)!
}

export function useAberta() {
  return useSessao().aberta!
}

export function ProvedorSessao({ children }: { children: ReactNode }) {
  const consultas = useQueryClient()
  const [carregando, setCarregando] = useState(true)
  const [falha, setFalha] = useState<unknown>(null)
  const [aberta, setAberta] = useState<Aberta | null>(null)
  const [sincronia, setSincronia] = useState(parada)
  const motor = useRef<Motor>(undefined)

  const abrir = useCallback(
    async (salva: Salva, acesso?: string) => {
      await cofre.gravar(NOME_SESSAO, JSON.stringify(salva))
      const pedir = criarCliente(
        {
          servidor: salva.servidor,
          refresh: salva.refresh,
          aoRenovar: (refresh) => {
            salva.refresh = refresh
            return cofre.gravar(NOME_SESSAO, JSON.stringify(salva))
          },
        },
        acesso,
      )
      const banco = await abrirBanco(salva.usuarioId, salva.tenantId)
      setSincronia(parada)
      motor.current = criarMotor(
        () => sincronizar(banco, pedir, salva.tenantId, () => void consultas.invalidateQueries()),
        setSincronia,
      )
      consultas.clear()
      setFalha(null)
      setAberta({ salva, banco, pedir })
      motor.current.rodar()
    },
    [consultas],
  )

  const fechar = useCallback(async () => {
    await motor.current?.parar()
    motor.current = undefined
    setAberta(null)
  }, [])

  useEffect(() => {
    const restaurar = async () => {
      const texto = await cofre.ler(NOME_SESSAO)
      if (texto) await abrir(JSON.parse(texto) as Salva)
    }
    restaurar()
      .catch(setFalha)
      .finally(() => setCarregando(false))
  }, [abrir])

  useEffect(() => {
    const rodar = () => motor.current?.rodar()
    const primeiroPlano = AppState.addEventListener('change', (estado) => estado === 'active' && rodar())
    const rede = addNetworkStateListener(({ isConnected }) => isConnected && rodar())
    return () => {
      primeiroPlano.remove()
      rede.remove()
    }
  }, [])

  const valor = useMemo<Contexto>(
    () => ({
      carregando,
      falha,
      aberta,
      sincronia,
      precisaEntrar: sincronia.erro instanceof ErroApi && sincronia.erro.status === 401,
      sincronizarAgora: () => motor.current?.rodar(),
      entrar: async ({ servidor, ...credenciais }) => {
        const tokens = await chamar<Esquemas['TokensMobile']>(`${servidor}/api/auth/mobile/entrar`, 'POST', credenciais)
        const perfil = await chamar<Esquemas['Perfil']>(`${servidor}/api/eu`, 'GET', undefined, tokens.accessToken)
        const espaco = perfil.espacos.find((e) => e.id === aberta?.salva.tenantId) ?? perfil.espacoAtual ?? perfil.espacos[0]
        if (!espaco) throw new ErroApi(404, 'sem_espaco', 'Crie um espaço no site antes de usar o aplicativo')
        await fechar()
        await aberta?.banco.closeAsync()
        await abrir(
          {
            servidor,
            email: perfil.email,
            usuarioId: perfil.usuarioId,
            tenantId: espaco.id,
            nomeEspaco: espaco.nome,
            guardados: [...new Set([...(aberta?.salva.usuarioId === perfil.usuarioId ? aberta.salva.guardados : []), espaco.id])],
            refresh: tokens.refreshToken,
          },
          tokens.accessToken,
        )
      },
      trocarEspaco: async ({ id, nome }) => {
        if (!aberta) return
        await fechar()
        await aberta.banco.closeAsync()
        await abrir({ ...aberta.salva, tenantId: id, nomeEspaco: nome, guardados: [...new Set([...aberta.salva.guardados, id])] })
      },
      sair: async () => {
        const encerrar = aberta?.pedir('POST', '/api/auth/sair').catch(() => undefined)
        await fechar()
        await encerrar
        if (aberta) {
          await aberta.banco.closeAsync()
          for (const tenantId of aberta.salva.guardados) await apagarBanco(aberta.salva.usuarioId, tenantId)
        }
        await cofre.apagar(NOME_SESSAO)
        consultas.clear()
        setFalha(null)
      },
    }),
    [carregando, falha, aberta, sincronia, abrir, fechar, consultas],
  )

  return <ContextoSessao value={valor}>{children}</ContextoSessao>
}
