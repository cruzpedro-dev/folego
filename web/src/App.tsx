import { useCallback, useEffect, useState } from 'react'
import { buscarEu, buscarStatus, sair, temSessao, type Status, type Usuario } from './api'
import { TelaAcesso } from './TelaAcesso'

type Estado = { tela: 'carregando' } | { tela: 'acesso' } | { tela: 'inicio'; usuario: Usuario }

function App() {
  const [estado, setEstado] = useState<Estado>(() => (temSessao() ? { tela: 'carregando' } : { tela: 'acesso' }))

  const carregarUsuario = useCallback(
    () =>
      buscarEu().then(
        (usuario) => setEstado({ tela: 'inicio', usuario }),
        () => setEstado({ tela: 'acesso' }),
      ),
    [],
  )

  // Abriu o app com sessão salva: confere o token e busca o nome.
  useEffect(() => {
    if (temSessao()) void carregarUsuario()
  }, [carregarUsuario])

  if (estado.tela === 'carregando') {
    return (
      <main className="inicio">
        <p className="lema">Carregando…</p>
      </main>
    )
  }

  if (estado.tela === 'acesso') {
    return <TelaAcesso aoEntrar={() => void carregarUsuario()} />
  }

  return (
    <Inicio
      usuario={estado.usuario}
      aoSair={() => {
        sair()
        setEstado({ tela: 'acesso' })
      }}
    />
  )
}

function Inicio({ usuario, aoSair }: { usuario: Usuario; aoSair: () => void }) {
  const [status, setStatus] = useState<Status | null>(null)

  useEffect(() => {
    const controle = new AbortController()
    buscarStatus(controle.signal)
      .then(setStatus)
      .catch(() => {})
    return () => controle.abort()
  }, [])

  return (
    <main className="inicio">
      <img src={`${import.meta.env.BASE_URL}logo.svg`} alt="" className="logo" width={96} height={96} />
      <h1>Olá, {usuario.nome.split(' ')[0]}!</h1>
      <p className="lema">Sua conta está pronta. Os módulos chegam nas próximas fases.</p>
      <p className="detalhe">{usuario.email}</p>

      <button type="button" className="botao botao--secundario" onClick={aoSair}>
        Sair
      </button>

      {status && <p className="detalhe">Fôlego {status.versao}</p>}
      <p className="aviso">Não substitui médico, nutricionista nem educador físico.</p>
    </main>
  )
}

export default App
