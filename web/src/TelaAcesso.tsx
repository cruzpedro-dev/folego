import { useState, type FormEvent, type ReactNode } from 'react'
import { cadastrar, entrar, ErroApi } from './api'

type Modo = 'entrar' | 'cadastrar'

type Props = { aoEntrar: () => void }

/** Entrar com e-mail e senha, ou criar a conta com um código de convite. */
export function TelaAcesso({ aoEntrar }: Props) {
  // Link de convite: https://.../?convite=ABCD-EFGH-JKMN abre direto no cadastro.
  const conviteDoLink = new URLSearchParams(window.location.search).get('convite') ?? ''

  const [modo, setModo] = useState<Modo>(conviteDoLink ? 'cadastrar' : 'entrar')
  const [nome, setNome] = useState('')
  const [email, setEmail] = useState('')
  const [senha, setSenha] = useState('')
  const [codigo, setCodigo] = useState(conviteDoLink)
  const [enviando, setEnviando] = useState(false)
  const [erro, setErro] = useState<ErroApi | null>(null)

  async function aoEnviar(evento: FormEvent) {
    evento.preventDefault()
    setEnviando(true)
    setErro(null)
    try {
      if (modo === 'entrar') {
        await entrar(email, senha)
      } else {
        await cadastrar({ nome, email, senha, codigoConvite: codigo })
        if (conviteDoLink) window.history.replaceState(null, '', window.location.pathname)
      }
      aoEntrar()
    } catch (e) {
      setErro(e instanceof ErroApi ? e : new ErroApi(0, 'Algo deu errado. Tente de novo.'))
    } finally {
      setEnviando(false)
    }
  }

  function trocarModo(novo: Modo) {
    setModo(novo)
    setErro(null)
  }

  const erroDoCampo = (campo: string) => erro?.campos[campo]?.join(' ')
  const cadastro = modo === 'cadastrar'

  return (
    <main className="acesso">
      <img src={`${import.meta.env.BASE_URL}logo.svg`} alt="" className="logo" width={72} height={72} />
      <h1>Fôlego</h1>
      <p className="lema">{cadastro ? 'Crie sua conta com o convite que você recebeu.' : 'Entre na sua conta.'}</p>

      <form className="formulario" onSubmit={aoEnviar} noValidate>
        {cadastro && (
          <Campo rotulo="Nome" erro={erroDoCampo('nome')}>
            <input value={nome} onChange={(e) => setNome(e.target.value)} autoComplete="name" required maxLength={100} />
          </Campo>
        )}

        <Campo rotulo="E-mail" erro={erroDoCampo('email')}>
          <input
            type="email"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            autoComplete={cadastro ? 'email' : 'username'}
            inputMode="email"
            required
          />
        </Campo>

        <Campo rotulo="Senha" erro={erroDoCampo('senha')} dica={cadastro ? 'Pelo menos 10 caracteres.' : undefined}>
          <input
            type="password"
            value={senha}
            onChange={(e) => setSenha(e.target.value)}
            autoComplete={cadastro ? 'new-password' : 'current-password'}
            required
            minLength={cadastro ? 10 : undefined}
          />
        </Campo>

        {cadastro && (
          <Campo rotulo="Código do convite" erro={erroDoCampo('codigoConvite')}>
            <input
              value={codigo}
              onChange={(e) => setCodigo(e.target.value)}
              placeholder="XXXX-XXXX-XXXX"
              autoCapitalize="characters"
              autoComplete="off"
              spellCheck={false}
              required
            />
          </Campo>
        )}

        {erro && Object.keys(erro.campos).length === 0 && (
          <p className="erro" role="alert">
            {erro.message}
          </p>
        )}

        <button type="submit" className="botao" disabled={enviando}>
          {enviando ? 'Aguarde…' : cadastro ? 'Criar conta' : 'Entrar'}
        </button>
      </form>

      <button type="button" className="link" onClick={() => trocarModo(cadastro ? 'entrar' : 'cadastrar')}>
        {cadastro ? 'Já tenho conta' : 'Tenho um convite'}
      </button>

      <p className="aviso">Não substitui médico, nutricionista nem educador físico.</p>
    </main>
  )
}

type CampoProps = { rotulo: string; erro?: string; dica?: string; children: ReactNode }

function Campo({ rotulo, erro, dica, children }: CampoProps) {
  return (
    <label className={`campo${erro ? ' campo--erro' : ''}`}>
      <span className="campo__rotulo">{rotulo}</span>
      {children}
      {erro ? (
        <span className="campo__erro" role="alert">
          {erro}
        </span>
      ) : (
        dica && <span className="campo__dica">{dica}</span>
      )}
    </label>
  )
}
