// Endereço da API: no PC, a API local; no deploy, a variável VITE_API_URL.
export const API_URL = import.meta.env.VITE_API_URL ?? 'http://localhost:5091'

const CHAVE_SESSAO = 'folego.sessao'

export type Status = { app: string; versao: string }
export type Usuario = { id: string; nome: string; email: string }
export type DadosCadastro = { nome: string; email: string; senha: string; codigoConvite: string }

type Sessao = { accessToken: string; refreshToken: string }

/** Erro devolvido pela API, já com as mensagens em português. */
export class ErroApi extends Error {
  readonly status: number
  readonly campos: Record<string, string[]>

  constructor(status: number, mensagem: string, campos: Record<string, string[]> = {}) {
    super(mensagem)
    this.status = status
    this.campos = campos
  }
}

// --- Sessão (tokens) no navegador -------------------------------------------------------------

function lerSessao(): Sessao | null {
  try {
    const bruto = localStorage.getItem(CHAVE_SESSAO)
    return bruto ? (JSON.parse(bruto) as Sessao) : null
  } catch {
    return null
  }
}

function salvarSessao(sessao: Sessao) {
  try {
    localStorage.setItem(CHAVE_SESSAO, JSON.stringify(sessao))
  } catch {
    // Navegador sem armazenamento (aba anônima etc.): a sessão dura só até fechar a página.
  }
  sessaoEmMemoria = sessao
}

let sessaoEmMemoria: Sessao | null = lerSessao()

export function temSessao() {
  return sessaoEmMemoria !== null
}

export function sair() {
  sessaoEmMemoria = null
  try {
    localStorage.removeItem(CHAVE_SESSAO)
  } catch {
    // nada a fazer
  }
}

// --- Pedidos à API ----------------------------------------------------------------------------

async function lerErro(resposta: Response): Promise<ErroApi> {
  try {
    const problema = (await resposta.json()) as { title?: string; detail?: string; errors?: Record<string, string[]> }
    const campos = problema.errors ?? {}
    const mensagem = problema.detail ?? Object.values(campos).flat()[0] ?? problema.title ?? 'Algo deu errado.'
    return new ErroApi(resposta.status, mensagem, campos)
  } catch {
    return new ErroApi(resposta.status, `A API respondeu ${resposta.status}.`)
  }
}

async function enviar(caminho: string, init: RequestInit = {}, comToken = false): Promise<Response> {
  const cabecalhos = new Headers(init.headers)
  if (init.body) cabecalhos.set('Content-Type', 'application/json')
  if (comToken && sessaoEmMemoria) cabecalhos.set('Authorization', `Bearer ${sessaoEmMemoria.accessToken}`)

  try {
    return await fetch(`${API_URL}${caminho}`, { ...init, headers: cabecalhos })
  } catch {
    throw new ErroApi(0, 'Não deu para falar com a API. Confira a internet.')
  }
}

/** Pedido autenticado: se o token venceu, renova uma vez e tenta de novo. */
async function enviarAutenticado(caminho: string, init: RequestInit = {}): Promise<Response> {
  let resposta = await enviar(caminho, init, true)
  if (resposta.status === 401 && (await renovar())) {
    resposta = await enviar(caminho, init, true)
  }
  if (resposta.status === 401) sair()
  return resposta
}

async function renovar(): Promise<boolean> {
  if (!sessaoEmMemoria) return false
  const resposta = await enviar('/api/auth/renovar', {
    method: 'POST',
    body: JSON.stringify({ refreshToken: sessaoEmMemoria.refreshToken }),
  })
  if (!resposta.ok) return false
  salvarSessao((await resposta.json()) as Sessao)
  return true
}

// --- Endpoints --------------------------------------------------------------------------------

export async function buscarStatus(signal?: AbortSignal): Promise<Status> {
  const resposta = await fetch(`${API_URL}/api/status`, { signal })
  if (!resposta.ok) throw new Error(`API respondeu ${resposta.status}`)
  return resposta.json() as Promise<Status>
}

export async function entrar(email: string, senha: string): Promise<void> {
  const resposta = await enviar('/api/auth/entrar', { method: 'POST', body: JSON.stringify({ email, senha }) })
  if (!resposta.ok) throw await lerErro(resposta)
  salvarSessao((await resposta.json()) as Sessao)
}

export async function cadastrar(dados: DadosCadastro): Promise<void> {
  const resposta = await enviar('/api/auth/registrar', { method: 'POST', body: JSON.stringify(dados) })
  if (!resposta.ok) throw await lerErro(resposta)
  await entrar(dados.email, dados.senha)
}

export async function buscarEu(): Promise<Usuario> {
  const resposta = await enviarAutenticado('/api/auth/eu')
  if (!resposta.ok) throw await lerErro(resposta)
  return resposta.json() as Promise<Usuario>
}
