import { useEffect, useState } from 'react'
import { buscarResumo, type ResumoSemana } from './api'
import { formatarNumero, plural } from './formato'
import { navegar } from './rotas'

const dia = (iso: string) => new Date(`${iso}T12:00:00`).toLocaleDateString('pt-BR', { day: '2-digit', month: '2-digit' })

/** Resumo da semana: números, destaques, o que melhorar e uma mensagem. */
export function TelaResumo() {
  const [semana, setSemana] = useState<'atual' | 'anterior'>('atual')
  const [dados, setDados] = useState<{ semana: string; valor?: ResumoSemana; erro?: string } | null>(null)

  useEffect(() => {
    let ativo = true
    buscarResumo(semana).then(
      (valor) => ativo && setDados({ semana, valor }),
      (e: unknown) => ativo && setDados({ semana, erro: e instanceof Error ? e.message : String(e) }),
    )
    return () => {
      ativo = false
    }
  }, [semana])

  const r = dados?.semana === semana ? dados.valor : null

  return (
    <main className="pagina">
      <header className="pagina__topo">
        <button type="button" className="link link--voltar" onClick={() => navegar('/')}>
          ← Início
        </button>
        <h1>Resumo da semana</h1>
        <div className="fichas-rapidas" role="group" aria-label="Semana">
          {(['atual', 'anterior'] as const).map((s) => (
            <button
              key={s}
              type="button"
              className={`ficha-rapida${semana === s ? ' ficha-rapida--ativa' : ''}`}
              aria-pressed={semana === s}
              onClick={() => setSemana(s)}
            >
              {s === 'atual' ? 'Esta semana' : 'Semana passada'}
            </button>
          ))}
        </div>
      </header>

      {dados?.erro && <p className="erro">{dados.erro}</p>}
      {!r ? (
        !dados?.erro && <p className="lema">Carregando…</p>
      ) : (
        <>
          <section className="cartao cartao--destaque">
            <h2>
              {dia(r.inicio)} a {dia(r.fim)}
              {r.emAndamento && ' · em andamento'}
            </h2>
            <p className="resumo__mensagem">{r.mensagem}</p>
          </section>

          <div className="cartoes">
            <section className="cartao">
              <h2>Treinos</h2>
              <p className="cartao__numero">
                {r.treinos.feitos} <span className="cartao__unidade">de {r.treinos.meta}</span>
              </p>
              {r.treinos.volumeKg > 0 && <p className="cartao__legenda">{formatarNumero(r.treinos.volumeKg, 0)} kg levantados</p>}
            </section>
            <section className="cartao">
              <h2>Água</h2>
              <p className="cartao__numero">
                {r.agua.diasNaMeta} <span className="cartao__unidade">{r.agua.diasNaMeta === 1 ? 'dia na meta' : 'dias na meta'}</span>
              </p>
              {r.agua.mediaMl > 0 && <p className="cartao__legenda">média de {formatarNumero(r.agua.mediaMl / 1000, 2)} L</p>}
            </section>
            <section className="cartao">
              <h2>Sono</h2>
              <p className="cartao__numero">
                {r.sono.mediaHoras != null ? formatarNumero(r.sono.mediaHoras) : '—'} <span className="cartao__unidade">h por noite</span>
              </p>
              <p className="cartao__legenda">{plural(r.sono.diasInformados, 'noite informada', 'noites informadas')}</p>
            </section>
            <section className="cartao">
              <h2>Alimentação</h2>
              <p className="cartao__numero">
                {r.alimentacao.mediaKcal != null ? formatarNumero(r.alimentacao.mediaKcal, 0) : '—'}{' '}
                <span className="cartao__unidade">kcal/dia</span>
              </p>
              <p className="cartao__legenda">
                {plural(r.alimentacao.diasRegistrados, 'dia', 'dias')} no diário
                {r.alimentacao.mediaProteinaG != null && ` · ${r.alimentacao.mediaProteinaG} g de proteína`}
              </p>
            </section>
            {r.peso.fim != null && (
              <section className="cartao cartao--largo">
                <h2>Peso nos check-ins</h2>
                <p className="cartao__numero">
                  {formatarNumero(r.peso.fim)} <span className="cartao__unidade">kg</span>
                </p>
                {r.peso.variacao != null && (
                  <p className="cartao__legenda">
                    {r.peso.variacao > 0 ? '+' : r.peso.variacao < 0 ? '−' : ''}
                    {formatarNumero(Math.abs(r.peso.variacao))} kg na semana
                  </p>
                )}
              </section>
            )}
          </div>

          {r.destaques.length > 0 && (
            <section className="secao">
              <h2>Destaques</h2>
              <ul className="lista-marcada lista-marcada--bom">
                {r.destaques.map((d) => (
                  <li key={d}>{d}</li>
                ))}
              </ul>
            </section>
          )}

          {r.atencao.length > 0 && (
            <section className="secao">
              <h2>Para a próxima semana</h2>
              <ul className="lista-marcada">
                {r.atencao.map((a) => (
                  <li key={a}>{a}</li>
                ))}
              </ul>
            </section>
          )}
        </>
      )}
    </main>
  )
}
