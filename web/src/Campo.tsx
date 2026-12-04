import type { ReactNode } from 'react'

type Props = { rotulo: string; erro?: string; dica?: string; children: ReactNode }

/** Rótulo + campo + mensagem de erro (ou dica) embaixo. */
export function Campo({ rotulo, erro, dica, children }: Props) {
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
