export const pagina = (origem: string) => `(function () {
  const ORIGEM = ${JSON.stringify(origem)}
  if (location.origin !== ORIGEM || window.moicashApp) return
  if (document.readyState !== 'loading') {
    location.reload()
    return
  }

  const espera = new Map()
  const arquivos = new Map()
  let ultimo = 0

  const pedir = (tipo, dados) =>
    new Promise((resolver) => {
      const id = ++ultimo
      espera.set(id, resolver)
      window.ReactNativeWebView.postMessage(JSON.stringify({ id, tipo, ...dados }))
    })

  const aberto = () => document.querySelector('[role="dialog"], [role="alertdialog"], [role="menu"], [role="listbox"]')

  window.moicashApp = {
    responder(id, resposta) {
      espera.get(id)?.(resposta)
      espera.delete(id)
    },
    voltar() {
      if (aberto()) {
        document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))
      } else if (['/', '/entrar'].includes(location.pathname)) {
        void pedir('fechar')
      } else {
        history.back()
      }
    },
  }

  const recusa = ({ status, codigo, mensagem }) => {
    if (!status) throw new TypeError(mensagem)
    return new Response(JSON.stringify({ codigo, title: mensagem }), {
      status,
      headers: { 'Content-Type': 'application/problem+json' },
    })
  }

  const peloAplicativo = async (tipo, dados) => {
    const resposta = await pedir(tipo, dados)
    return resposta.ok ? new Response(null, { status: 204 }) : recusa(resposta)
  }

  const buscar = window.fetch.bind(window)

  const comSessao = async (requisicao) => {
    let usado
    for (let tentativa = 0; ; tentativa++) {
      const sessao = await pedir('acesso', { usado })
      if (!sessao.ok) return recusa(sessao)
      usado = sessao.valor
      const envio = requisicao.clone()
      envio.headers.set('Authorization', 'Bearer ' + usado)
      const resposta = await buscar(envio)
      if (resposta.status !== 401 || tentativa > 0) return resposta
    }
  }

  window.fetch = async (entrada, opcoes) => {
    const requisicao = new Request(entrada, opcoes)
    const { origin, pathname } = new URL(requisicao.url)
    if (origin !== ORIGEM || !pathname.startsWith('/api/')) return buscar(requisicao)
    const leitura = ['GET', 'HEAD'].includes(requisicao.method)
    if (pathname === '/api/auth/entrar') return peloAplicativo('entrar', { dados: await requisicao.json() })
    if (pathname === '/api/auth/sair') {
      void pedir('sair')
      return new Promise(() => undefined)
    }
    if (pathname.startsWith('/api/auth/')) return buscar(requisicao)
    const escolhido = /^\\/api\\/espacos\\/([^/]+)\\/selecionar$/.exec(pathname)
    if (escolhido) return peloAplicativo('trocarEspaco', { espacoId: escolhido[1] })
    const resposta = await comSessao(requisicao)
    if (leitura || !resposta.ok) return resposta
    if (['/api/espacos', '/api/espacos/', '/api/convites/aceitar'].includes(pathname)) await pedir('conferirEspaco')
    else void pedir('mudou')
    return resposta
  }

  const criarEndereco = URL.createObjectURL.bind(URL)
  const soltarEndereco = URL.revokeObjectURL.bind(URL)
  URL.createObjectURL = (objeto) => {
    const endereco = criarEndereco(objeto)
    arquivos.set(endereco, objeto)
    return endereco
  }
  URL.revokeObjectURL = (endereco) => {
    arquivos.delete(endereco)
    soltarEndereco(endereco)
  }

  const clicar = HTMLAnchorElement.prototype.click
  HTMLAnchorElement.prototype.click = function () {
    const arquivo = arquivos.get(this.href)
    if (!arquivo || !this.download) return clicar.call(this)
    const nome = this.download
    const leitor = new FileReader()
    leitor.onload = () => {
      const conteudo = String(leitor.result)
      void pedir('arquivo', { nome, mime: arquivo.type, conteudo: conteudo.slice(conteudo.indexOf(',') + 1) })
    }
    leitor.readAsDataURL(arquivo)
  }

  let cameraPedida = false
  document.addEventListener(
    'click',
    (evento) => {
      const campo = evento.target
      if (cameraPedida || campo?.type !== 'file' || !campo.accept.includes('image/')) return
      evento.preventDefault()
      evento.stopPropagation()
      void pedir('camera').then(() => {
        cameraPedida = true
        campo.click()
      })
    },
    true,
  )

  window.print = () => {
    const copia = document.documentElement.cloneNode(true)
    copia.querySelectorAll('script, link, style').forEach((item) => item.remove())
    const regras = [...document.styleSheets].flatMap((folha) => [...folha.cssRules].map((regra) => regra.cssText))
    const estilo = document.createElement('style')
    estilo.textContent = regras.join('\\n')
    copia.querySelector('head').append(estilo)
    void pedir('imprimir', { html: '<!doctype html>' + copia.outerHTML })
  }

  Object.defineProperty(navigator, 'clipboard', {
    value: { writeText: (texto) => pedir('copiar', { texto }).then(() => undefined) },
  })

  const avisarTema = () => void pedir('tema', { escolha: localStorage.getItem('theme') ?? 'system' })
  document.addEventListener('DOMContentLoaded', () => {
    avisarTema()
    new MutationObserver(avisarTema).observe(document.documentElement, { attributeFilter: ['class'] })
  })
})();
true;`

export const responder = (id: number, resposta: unknown) => `window.moicashApp?.responder(${id}, ${JSON.stringify(resposta)}); true;`

export const VOLTAR = 'window.moicashApp?.voltar(); true;'

export const ATUALIZAR = "window.dispatchEvent(new Event('visibilitychange')); true;"
