import { useEffect, useState } from 'react'
import { buscarStatus, type Status } from './api'

type Conexao =
  | { estado: 'carregando' }
  | { estado: 'ok'; status: Status }
  | { estado: 'erro'; mensagem: string }

function App() {
  const [conexao, setConexao] = useState<Conexao>({ estado: 'carregando' })

  useEffect(() => {
    const controle = new AbortController()
    buscarStatus(controle.signal)
      .then((status) => setConexao({ estado: 'ok', status }))
      .catch((erro: unknown) => {
        if (controle.signal.aborted) return
        setConexao({ estado: 'erro', mensagem: erro instanceof Error ? erro.message : String(erro) })
      })
    return () => controle.abort()
  }, [])

  return (
    <main className="inicio">
      <img src={`${import.meta.env.BASE_URL}logo.svg`} alt="" className="logo" width={96} height={96} />
      <h1>Fôlego</h1>
      <p className="lema">Nutrição, treino, hábitos e exames num lugar só.</p>

      <p className={`conexao conexao--${conexao.estado}`} role="status">
        {conexao.estado === 'carregando' && 'Conectando à API…'}
        {conexao.estado === 'ok' && `API conectada · versão ${conexao.status.versao}`}
        {conexao.estado === 'erro' && `API fora do ar (${conexao.mensagem})`}
      </p>

      <p className="aviso">Não substitui médico, nutricionista nem educador físico.</p>
    </main>
  )
}

export default App
