// Endereço da API: no PC, a API local; no deploy, a variável VITE_API_URL.
export const API_URL = import.meta.env.VITE_API_URL ?? 'http://localhost:5091'

const CHAVE_SESSAO = 'folego.sessao'

export type Status = { app: string; versao: string }
export type Usuario = { id: string; nome: string; email: string }
export type DadosCadastro = { nome: string; email: string; senha: string; codigoConvite: string }

type TokensLogin = { accessToken: string; refreshToken: string }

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

function lerSessao(): TokensLogin | null {
  try {
    const bruto = localStorage.getItem(CHAVE_SESSAO)
    return bruto ? (JSON.parse(bruto) as TokensLogin) : null
  } catch {
    return null
  }
}

function salvarSessao(sessao: TokensLogin) {
  try {
    localStorage.setItem(CHAVE_SESSAO, JSON.stringify(sessao))
  } catch {
    // Navegador sem armazenamento (aba anônima etc.): a sessão dura só até fechar a página.
  }
  sessaoEmMemoria = sessao
}

let sessaoEmMemoria: TokensLogin | null = lerSessao()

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
  salvarSessao((await resposta.json()) as TokensLogin)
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
  salvarSessao((await resposta.json()) as TokensLogin)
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

// --- Perfil e plano ---------------------------------------------------------------------------

export type Sexo = 'Masculino' | 'Feminino'
export type NivelAtividade = 'Sedentario' | 'Leve' | 'Moderado' | 'Intenso' | 'MuitoIntenso'
export type Objetivo = 'Emagrecer' | 'Manter' | 'GanharMassa' | 'Saude'

export type DadosPerfil = {
  dataNascimento: string // AAAA-MM-DD
  sexo: Sexo
  alturaCm: number
  pesoKg: number
  pesoMetaKg: number | null
  nivelAtividade: NivelAtividade
  objetivo: Objetivo
  diasAcademiaPorSemana: number
  vegetariano: boolean
  vegano: boolean
  semLactose: boolean
  semGluten: boolean
  alergias: string | null
  gestanteOuAmamentando: boolean
  condicaoSaudeDieta: boolean
  historicoTranstornoAlimentar: boolean
}

export type Perfil = DadosPerfil & { idade: number; atualizadoEm: string }

export type Plano = {
  tmbKcal: number
  gastoDiarioKcal: number
  metaKcal: number
  macros: { proteinaG: number; carboidratoG: number; gorduraG: number }
  aguaMl: number
  avisos: string[]
}

export type ResultadoPlano = { imc: number; categoriaImc: string; plano: Plano | null; bloqueio: string | null }

/** Perfil da pessoa logada, ou null se ainda não preencheu. */
export async function buscarPerfil(): Promise<Perfil | null> {
  const resposta = await enviarAutenticado('/api/perfil')
  if (resposta.status === 404) return null
  if (!resposta.ok) throw await lerErro(resposta)
  return resposta.json() as Promise<Perfil>
}

export async function salvarPerfil(dados: DadosPerfil): Promise<Perfil> {
  const resposta = await enviarAutenticado('/api/perfil', { method: 'PUT', body: JSON.stringify(dados) })
  if (!resposta.ok) throw await lerErro(resposta)
  return resposta.json() as Promise<Perfil>
}

export async function buscarPlano(): Promise<ResultadoPlano> {
  const resposta = await enviarAutenticado('/api/perfil/plano')
  if (!resposta.ok) throw await lerErro(resposta)
  return resposta.json() as Promise<ResultadoPlano>
}

// --- Treino -----------------------------------------------------------------------------------

export type Medida = 'Repeticoes' | 'Segundos'

export type ExercicioResumo = {
  slug: string
  nome: string
  musculo: string
  musculoNome: string
  equipamento: string
  equipamentoNome: string
  medida: Medida
  usaCarga: boolean
}

export type ExercicioDetalhe = ExercicioResumo & {
  musculosSecundarios: string[]
  tipo: 'Composto' | 'Isolado'
  execucao: string[]
  dica: string
}

export type ItemFicha = {
  id: number
  ordem: number
  exercicio: ExercicioResumo
  series: number
  repsMin: number
  repsMax: number
  descansoSeg: number
}

export type Ficha = { id: number; letra: string; nome: string; itens: ItemFicha[] }

export type PlanoTreino = {
  id: number
  nome: string
  descricao: string
  diasPorSemana: number
  criadoEm: string
  proximaFichaId: number | null
  sessaoEmAndamentoId: number | null
  semana: { treinosFeitos: number; meta: number }
  fichas: Ficha[]
}

export type Sugestao = { tipo: 'PrimeiraVez' | 'Subir' | 'Manter' | 'Baixar'; cargaKg: number | null; mensagem: string }

export type SerieFeita = { cargaKg: number; repeticoes: number }

export type Serie = SerieFeita & { id: number; exercicioSlug: string; ordem: number; registradaEm: string }

export type ExercicioSessao = {
  exercicio: ExercicioResumo
  itemId: number | null
  series: number
  repsMin: number
  repsMax: number
  descansoSeg: number
  sugestao: Sugestao
  ultimaVezEm: string | null
  ultimaVez: SerieFeita[]
  feitas: Serie[]
}

export type Sessao = {
  id: number
  fichaId: number | null
  letra: string
  nomeFicha: string
  iniciadaEm: string
  finalizadaEm: string | null
  exercicios: ExercicioSessao[]
}

export type SessaoResumo = {
  id: number
  letra: string
  nomeFicha: string
  iniciadaEm: string
  finalizadaEm: string | null
  series: number
  exercicios: number
  volumeKg: number
}

export type PontoProgresso = { sessaoId: number; data: string; cargaMaxKg: number; repsNaCargaMax: number; volumeKg: number; series: number }

async function pedir<T>(caminho: string, init: RequestInit = {}): Promise<T> {
  const resposta = await enviarAutenticado(caminho, init)
  if (!resposta.ok) throw await lerErro(resposta)
  return (resposta.status === 204 ? undefined : await resposta.json()) as T
}

/** Treino atual, ou null se ainda não montou. */
export async function buscarTreino(): Promise<PlanoTreino | null> {
  const resposta = await enviarAutenticado('/api/treino')
  if (resposta.status === 404) return null
  if (!resposta.ok) throw await lerErro(resposta)
  return resposta.json() as Promise<PlanoTreino>
}

export const gerarTreino = (diasPorSemana: number) =>
  pedir<PlanoTreino>('/api/treino/gerar', { method: 'POST', body: JSON.stringify({ diasPorSemana }) })

export const atualizarItem = (
  itemId: number,
  dados: { exercicioSlug: string; series: number; repsMin: number; repsMax: number; descansoSeg: number },
) => pedir<ItemFicha>(`/api/treino/itens/${itemId}`, { method: 'PUT', body: JSON.stringify(dados) })

export const buscarExercicio = (slug: string) => pedir<ExercicioDetalhe>(`/api/exercicios/${slug}`)

export const buscarAlternativas = (slug: string) => pedir<ExercicioResumo[]>(`/api/exercicios/${slug}/alternativas`)

export const buscarProgresso = (slug: string) => pedir<PontoProgresso[]>(`/api/exercicios/${slug}/progresso`)

export const listarSessoes = (limite = 10) => pedir<SessaoResumo[]>(`/api/treino/sessoes?limite=${limite}`)

export const iniciarSessao = (fichaId: number) =>
  pedir<Sessao>('/api/treino/sessoes', { method: 'POST', body: JSON.stringify({ fichaId }) })

export const buscarSessao = (id: number) => pedir<Sessao>(`/api/treino/sessoes/${id}`)

export const descartarSessao = (id: number) => pedir<void>(`/api/treino/sessoes/${id}`, { method: 'DELETE' })

export const registrarSerie = (sessaoId: number, exercicioSlug: string, cargaKg: number, repeticoes: number) =>
  pedir<Serie>(`/api/treino/sessoes/${sessaoId}/series`, {
    method: 'POST',
    body: JSON.stringify({ exercicioSlug, cargaKg, repeticoes }),
  })

export const apagarSerie = (sessaoId: number, serieId: number) =>
  pedir<void>(`/api/treino/sessoes/${sessaoId}/series/${serieId}`, { method: 'DELETE' })

export const finalizarSessao = (id: number) => pedir<Sessao>(`/api/treino/sessoes/${id}/finalizar`, { method: 'POST' })

// --- Hábitos ----------------------------------------------------------------------------------

export type DiaHabitos = { data: string; aguaMl: number; sonoHoras: number | null; passos: number | null }

export type Habitos = {
  hoje: string
  dia: DiaHabitos
  metas: { aguaMl: number; sonoHoras: number; passos: number }
  sequenciaAgua: number
  ultimos7Dias: DiaHabitos[]
}

export const buscarHabitos = () => pedir<Habitos>('/api/habitos')

export const adicionarAgua = (ml: number) =>
  pedir<Habitos>('/api/habitos/agua', { method: 'POST', body: JSON.stringify({ ml }) })

export const salvarDia = (data: string, sonoHoras: number | null, passos: number | null) =>
  pedir<Habitos>(`/api/habitos/${data}`, { method: 'PUT', body: JSON.stringify({ sonoHoras, passos }) })
// --- Alimentação (TACO, diário, favoritas) ----------------------------------------------------

export type Refeicao = 'CafeDaManha' | 'Almoco' | 'Lanche' | 'Jantar' | 'Ceia'

export type Nutrientes = {
  kcal: number
  proteinaG: number
  carboidratoG: number
  gorduraG: number
  fibraG: number
  sodioMg: number
}

export type AlimentoResumo = {
  id: number
  nome: string
  grupo: string
  kcal: number
  proteinaG: number
  carboidratoG: number
  gorduraG: number
}

export type ItemDiario = { id: number; refeicao: Refeicao; alimento: AlimentoResumo; gramas: number; nutrientes: Nutrientes }

export type RefeicaoDiario = { refeicao: Refeicao; nome: string; totais: Nutrientes; itens: ItemDiario[] }

export type Diario = {
  data: string
  metas: { kcal: number; proteinaG: number; carboidratoG: number; gorduraG: number } | null
  totais: Nutrientes
  refeicoes: RefeicaoDiario[]
  fonte: string
}

export type Favorita = {
  id: number
  nome: string
  totais: Nutrientes
  itens: { alimento: AlimentoResumo; gramas: number; nutrientes: Nutrientes }[]
}

export const pesquisarAlimentos = (busca: string, signal?: AbortSignal) =>
  pedir<AlimentoResumo[]>(`/api/alimentos?busca=${encodeURIComponent(busca)}&limite=25`, { signal })

export const buscarDiario = (data: string) => pedir<Diario>(`/api/diario?data=${data}`)

export const registrarAlimento = (data: string, refeicao: Refeicao, alimentoId: number, gramas: number) =>
  pedir<Diario>('/api/diario', { method: 'POST', body: JSON.stringify({ data, refeicao, alimentoId, gramas }) })

export const atualizarRegistro = (id: number, refeicao: Refeicao, gramas: number) =>
  pedir<Diario>(`/api/diario/${id}`, { method: 'PUT', body: JSON.stringify({ refeicao, gramas }) })

export const apagarRegistro = (id: number) => pedir<Diario>(`/api/diario/${id}`, { method: 'DELETE' })

export const listarFavoritas = () => pedir<Favorita[]>('/api/favoritas')

export const favoritaDoDiario = (nome: string, data: string, refeicao: Refeicao) =>
  pedir<Favorita>('/api/favoritas/do-diario', { method: 'POST', body: JSON.stringify({ nome, data, refeicao }) })

export const apagarFavorita = (id: number) => pedir<void>(`/api/favoritas/${id}`, { method: 'DELETE' })

export const usarFavorita = (id: number, data: string, refeicao: Refeicao) =>
  pedir<Diario>(`/api/favoritas/${id}/registrar`, { method: 'POST', body: JSON.stringify({ data, refeicao }) })
export type Cardapio = {
  data: string
  metaKcal: number
  totais: Nutrientes
  refeicoes: {
    refeicao: Refeicao
    nome: string
    metaKcal: number
    totais: Nutrientes
    itens: { alimento: AlimentoResumo; gramas: number; nutrientes: Nutrientes }[]
  }[]
  aviso: string
}

export const buscarCardapio = (data: string) => pedir<Cardapio>(`/api/cardapio?data=${data}`)

export const registrarCardapio = (data: string, refeicao: Refeicao) =>
  pedir<Diario>('/api/cardapio/registrar', { method: 'POST', body: JSON.stringify({ data, refeicao }) })
// --- Check-in semanal e plano adaptativo ------------------------------------------------------

export type CheckinItem = { id: number; data: string; pesoKg: number; cinturaCm: number | null; observacao: string | null }

export type Checkins = {
  checkins: CheckinItem[]
  proximoCheckin: string | null
  checkinPendente: boolean
  analise: {
    dadosSuficientes: boolean
    tendenciaKgPorSemana: number | null
    percentualPorSemana: number | null
    deltaKcal: number
    mensagem: string
  }
  ajusteAtualKcal: number
  ajustes: { data: string; deltaKcal: number; ajusteTotalKcal: number; motivo: string }[]
  plano: ResultadoPlano | null
}

export const buscarCheckins = () => pedir<Checkins>('/api/checkins')

export const registrarCheckin = (dados: { data?: string; pesoKg: number; cinturaCm: number | null; observacao: string | null }) =>
  pedir<Checkins>('/api/checkins', { method: 'POST', body: JSON.stringify(dados) })

export const apagarCheckin = (id: number) => pedir<void>(`/api/checkins/${id}`, { method: 'DELETE' })
// --- Calendário -------------------------------------------------------------------------------

export type DiaCalendario = {
  data: string
  treinos: number
  letrasTreino: string[]
  checkin: boolean
  aguaMl: number
  bateuAgua: boolean
  kcal: number | null
  sonoHoras: number | null
  passos: number | null
}

export type CalendarioMes = {
  mes: string
  hoje: string
  metaAguaMl: number
  metaKcal: number | null
  resumo: { treinos: number; checkins: number; diasMetaAgua: number; diasComDiario: number }
  dias: DiaCalendario[]
}

export const buscarCalendario = (mes: string) => pedir<CalendarioMes>(`/api/calendario?mes=${mes}`)
// --- Economia ---------------------------------------------------------------------------------

export type ConfigEconomia = { mensalidadeAcademia: number | null; precoDelivery: number | null; custoRefeicaoCasa: number | null }

export type Economia = {
  mes: string
  config: ConfigEconomia
  treinosNoMes: number
  custoPorTreino: number | null
  refeicoesEmCasa: number
  economiaDelivery: number | null
  suplementos: { id: number; data: string; descricao: string; valor: number }[]
  totalSuplementos: number
}

export const buscarEconomia = (mes: string) => pedir<Economia>(`/api/economia?mes=${mes}`)

export const salvarConfigEconomia = (config: ConfigEconomia) =>
  pedir<ConfigEconomia>('/api/economia/config', { method: 'PUT', body: JSON.stringify(config) })

export const adicionarSuplemento = (descricao: string, valor: number) =>
  pedir<{ id: number }>('/api/economia/suplementos', { method: 'POST', body: JSON.stringify({ descricao, valor }) })

export const apagarSuplemento = (id: number) => pedir<void>(`/api/economia/suplementos/${id}`, { method: 'DELETE' })
// --- Receitas, dicas e resumo semanal ---------------------------------------------------------

export type CategoriaReceita = 'CafeDaManha' | 'Lanche' | 'PratoPrincipal' | 'Doce'

export type ReceitaResumo = {
  slug: string
  nome: string
  categoria: CategoriaReceita
  categoriaNome: string
  tempoMinutos: number
  porPorcao: Nutrientes
  serveParaVoce: boolean
}

export type ReceitaDetalhe = Omit<ReceitaResumo, never> & {
  porcoes: number
  ingredientes: { medida: string; alimento: AlimentoResumo | null; gramas: number }[]
  preparo: string[]
  dica: string
  fonte: string
}

export const listarReceitas = (categoria: CategoriaReceita | null, todas: boolean) =>
  pedir<ReceitaResumo[]>(`/api/receitas?todas=${todas}${categoria ? `&categoria=${categoria}` : ''}`)

export const buscarReceita = (slug: string) => pedir<ReceitaDetalhe>(`/api/receitas/${slug}`)

export const registrarReceita = (slug: string, refeicao: Refeicao, porcoes: number) =>
  pedir<void>(`/api/receitas/${slug}/registrar`, { method: 'POST', body: JSON.stringify({ refeicao, porcoes }) })

export type Dica = { codigo: string; categoria: string; titulo: string; texto: string; prioridade: number }

export const buscarDicas = () => pedir<{ data: string; dicas: Dica[] }>('/api/dicas')

export type ResumoSemana = {
  inicio: string
  fim: string
  emAndamento: boolean
  treinos: { feitos: number; meta: number; volumeKg: number }
  agua: { diasNaMeta: number; mediaMl: number; metaMl: number }
  sono: { mediaHoras: number | null; diasInformados: number }
  mediaPassos: number | null
  alimentacao: { diasRegistrados: number; mediaKcal: number | null; metaKcal: number | null; mediaProteinaG: number | null; metaProteinaG: number | null }
  peso: { inicio: number | null; fim: number | null; variacao: number | null }
  destaques: string[]
  atencao: string[]
  mensagem: string
}

export const buscarResumo = (semana: 'atual' | 'anterior') => pedir<ResumoSemana>(`/api/resumo-semanal?semana=${semana}`)
// --- Notificações (Web Push) ------------------------------------------------------------------

export type DiaSemana = 'Sunday' | 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday'

/** Horários em "HH:mm:ss", no horário de Brasília. */
export type PreferenciasLembretes = {
  agua: boolean
  aguaInicio: string
  aguaFim: string
  aguaIntervaloHoras: number
  treino: boolean
  treinoHorario: string
  checkin: boolean
  checkinDia: DiaSemana
  checkinHorario: string
}

export type EstadoNotificacoes = {
  configurado: boolean
  chavePublica: string | null
  aparelhos: number
  preferencias: PreferenciasLembretes
}

export const buscarNotificacoes = () => pedir<EstadoNotificacoes>('/api/notificacoes')

export const salvarPreferenciasLembretes = (dados: PreferenciasLembretes) =>
  pedir<PreferenciasLembretes>('/api/notificacoes/preferencias', { method: 'PUT', body: JSON.stringify(dados) })

export const testarNotificacao = () =>
  pedir<{ enviadas: number; removidas: number; falhas: number }>('/api/notificacoes/teste', { method: 'POST' })

export function notificacoesSuportadas() {
  return 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window
}

function base64UrlParaBytes(texto: string): Uint8Array<ArrayBuffer> {
  const base64 = texto.replace(/-/g, '+').replace(/_/g, '/').padEnd(Math.ceil(texto.length / 4) * 4, '=')
  return Uint8Array.from(atob(base64), (c) => c.charCodeAt(0))
}

function mesmaChave(inscricao: PushSubscription, chavePublica: string) {
  const atual = inscricao.options.applicationServerKey
  if (!atual) return false
  const a = new Uint8Array(atual)
  const b = base64UrlParaBytes(chavePublica)
  return a.length === b.length && a.every((x, i) => x === b[i])
}

async function inscricaoAtual(): Promise<PushSubscription | null> {
  const registro = await navigator.serviceWorker.getRegistration()
  return (await registro?.pushManager.getSubscription()) ?? null
}

/**
 * Pede a permissão, inscreve este aparelho e manda a inscrição para a API.
 * Chamar a partir de um toque da pessoa (o navegador só mostra o pedido de permissão assim).
 */
export async function ativarNotificacoes(): Promise<EstadoNotificacoes> {
  if (!notificacoesSuportadas()) {
    throw new ErroApi(0, 'Este navegador não recebe notificações. No iPhone, adicione o app à tela de início primeiro.')
  }
  const estado = await buscarNotificacoes()
  if (!estado.configurado || !estado.chavePublica) {
    throw new ErroApi(503, 'As notificações não estão configuradas no servidor.')
  }
  if ((await Notification.requestPermission()) !== 'granted') {
    throw new ErroApi(0, 'As notificações estão bloqueadas. Libere nas configurações do navegador.')
  }

  const registro = await navigator.serviceWorker.ready
  let inscricao = await registro.pushManager.getSubscription()
  if (inscricao && !mesmaChave(inscricao, estado.chavePublica)) {
    // O servidor trocou as chaves: a inscrição antiga não serve mais.
    await inscricao.unsubscribe()
    inscricao = null
  }
  inscricao ??= await registro.pushManager.subscribe({
    userVisibleOnly: true,
    applicationServerKey: base64UrlParaBytes(estado.chavePublica),
  })
  return pedir<EstadoNotificacoes>('/api/notificacoes/inscricoes', { method: 'POST', body: JSON.stringify(inscricao.toJSON()) })
}

/** Para de receber neste aparelho (as preferências continuam guardadas). */
export async function desativarNotificacoes(): Promise<void> {
  if (!notificacoesSuportadas()) return
  const inscricao = await inscricaoAtual()
  if (!inscricao) return
  try {
    await pedir<void>('/api/notificacoes/inscricoes/remover', {
      method: 'POST',
      body: JSON.stringify({ endpoint: inscricao.endpoint }),
    })
  } finally {
    // Cancela no aparelho mesmo se a API não respondeu: o serviço de push passa a responder 410 e a API apaga.
    await inscricao.unsubscribe()
  }
}

/** Ao abrir o app logado: reenvia a inscrição (o navegador pode tê-la trocado sozinho). */
export async function sincronizarNotificacoes(): Promise<void> {
  if (!notificacoesSuportadas() || Notification.permission !== 'granted') return
  const inscricao = await inscricaoAtual()
  if (!inscricao) return
  await pedir<EstadoNotificacoes>('/api/notificacoes/inscricoes', { method: 'POST', body: JSON.stringify(inscricao.toJSON()) })
}

/** Sair da conta: este aparelho deixa de receber os lembretes dela antes de apagar o token. */
export async function sairDaConta(): Promise<void> {
  try {
    await desativarNotificacoes()
  } catch {
    // Sem internet ou token vencido: sai mesmo assim (a inscrição já foi cancelada no aparelho).
  }
  sair()
}
