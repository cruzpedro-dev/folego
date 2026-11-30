// Endereço da API: no PC, a API local; no deploy, a variável VITE_API_URL.
export const API_URL = import.meta.env.VITE_API_URL ?? 'http://localhost:5091'

export type Status = { app: string; versao: string }

export async function buscarStatus(signal?: AbortSignal): Promise<Status> {
  const resposta = await fetch(`${API_URL}/api/status`, { signal })
  if (!resposta.ok) throw new Error(`API respondeu ${resposta.status}`)
  return resposta.json() as Promise<Status>
}
