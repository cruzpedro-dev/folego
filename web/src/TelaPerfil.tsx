import { useState, type FormEvent } from 'react'
import {
  ErroApi,
  salvarPerfil,
  type DadosPerfil,
  type NivelAtividade,
  type Objetivo,
  type Perfil,
  type Sexo,
} from './api'
import { Campo } from './Campo'

const NIVEIS: { valor: NivelAtividade; nome: string; descricao: string }[] = [
  { valor: 'Sedentario', nome: 'Sedentário', descricao: 'Pouco ou nenhum exercício' },
  { valor: 'Leve', nome: 'Leve', descricao: 'Exercício leve 1 a 3 dias por semana' },
  { valor: 'Moderado', nome: 'Moderado', descricao: 'Exercício moderado 3 a 5 dias por semana' },
  { valor: 'Intenso', nome: 'Intenso', descricao: 'Exercício pesado 6 a 7 dias por semana' },
  { valor: 'MuitoIntenso', nome: 'Muito intenso', descricao: 'Treino pesado todo dia ou trabalho físico' },
]

const OBJETIVOS: { valor: Objetivo; nome: string }[] = [
  { valor: 'Emagrecer', nome: 'Emagrecer' },
  { valor: 'Manter', nome: 'Manter o peso' },
  { valor: 'GanharMassa', nome: 'Ganhar massa' },
  { valor: 'Saude', nome: 'Mais saúde' },
]

type Formulario = {
  dataNascimento: string
  sexo: Sexo | ''
  alturaCm: string
  pesoKg: string
  pesoMetaKg: string
  nivelAtividade: NivelAtividade | ''
  objetivo: Objetivo | ''
  diasAcademiaPorSemana: string
  vegetariano: boolean
  vegano: boolean
  semLactose: boolean
  semGluten: boolean
  alergias: string
  gestanteOuAmamentando: boolean
  condicaoSaudeDieta: boolean
  historicoTranstornoAlimentar: boolean
}

/** 75.5 → "75,5" (como a pessoa digita no Brasil). */
const decimalBr = (n: number) => String(n).replace('.', ',')

function formularioInicial(p: Perfil | null): Formulario {
  return {
    dataNascimento: p?.dataNascimento ?? '',
    sexo: p?.sexo ?? '',
    alturaCm: p ? String(p.alturaCm) : '',
    pesoKg: p ? decimalBr(p.pesoKg) : '',
    pesoMetaKg: p?.pesoMetaKg != null ? decimalBr(p.pesoMetaKg) : '',
    nivelAtividade: p?.nivelAtividade ?? '',
    objetivo: p?.objetivo ?? '',
    diasAcademiaPorSemana: p ? String(p.diasAcademiaPorSemana) : '3',
    vegetariano: p?.vegetariano ?? false,
    vegano: p?.vegano ?? false,
    semLactose: p?.semLactose ?? false,
    semGluten: p?.semGluten ?? false,
    alergias: p?.alergias ?? '',
    gestanteOuAmamentando: p?.gestanteOuAmamentando ?? false,
    condicaoSaudeDieta: p?.condicaoSaudeDieta ?? false,
    historicoTranstornoAlimentar: p?.historicoTranstornoAlimentar ?? false,
  }
}

/** Aceita "72,5" (vírgula) e "72.5". */
const numero = (texto: string) => Number(texto.trim().replace(',', '.'))

function validar(f: Formulario): Record<string, string> {
  const erros: Record<string, string> = {}
  if (!f.dataNascimento) erros.dataNascimento = 'Informe sua data de nascimento.'
  if (!f.sexo) erros.sexo = 'Escolha uma opção.'
  if (!f.alturaCm || !Number.isFinite(numero(f.alturaCm))) erros.alturaCm = 'Informe sua altura em centímetros.'
  if (!f.pesoKg || !Number.isFinite(numero(f.pesoKg))) erros.pesoKg = 'Informe seu peso.'
  if (f.pesoMetaKg && !Number.isFinite(numero(f.pesoMetaKg))) erros.pesoMetaKg = 'Número inválido.'
  if (!f.nivelAtividade) erros.nivelAtividade = 'Escolha uma opção.'
  if (!f.objetivo) erros.objetivo = 'Escolha uma opção.'
  return erros
}

type Props = { perfil: Perfil | null; aoSalvar: (perfil: Perfil) => void; aoCancelar?: () => void; aoSair?: () => void }

/** Primeiro acesso (perfil vazio) ou edição do perfil. */
export function TelaPerfil({ perfil, aoSalvar, aoCancelar, aoSair }: Props) {
  const [f, setF] = useState<Formulario>(() => formularioInicial(perfil))
  const [erros, setErros] = useState<Record<string, string>>({})
  const [erroGeral, setErroGeral] = useState<string | null>(null)
  const [enviando, setEnviando] = useState(false)

  // Ao mexer num campo, some o erro dele (o resto continua até o próximo envio).
  const mudar = <K extends keyof Formulario>(campo: K, valor: Formulario[K]) => {
    setF((atual) => ({ ...atual, [campo]: valor }))
    setErros((atuais) => {
      if (!(campo in atuais)) return atuais
      const { [campo]: _removido, ...resto } = atuais
      return resto
    })
  }

  async function aoEnviar(evento: FormEvent) {
    evento.preventDefault()
    setErroGeral(null)

    const locais = validar(f)
    setErros(locais)
    if (Object.keys(locais).length > 0) return

    const dados: DadosPerfil = {
      dataNascimento: f.dataNascimento,
      sexo: f.sexo as Sexo,
      alturaCm: Math.round(numero(f.alturaCm)),
      pesoKg: numero(f.pesoKg),
      pesoMetaKg: f.pesoMetaKg ? numero(f.pesoMetaKg) : null,
      nivelAtividade: f.nivelAtividade as NivelAtividade,
      objetivo: f.objetivo as Objetivo,
      diasAcademiaPorSemana: Number(f.diasAcademiaPorSemana),
      vegetariano: f.vegetariano || f.vegano,
      vegano: f.vegano,
      semLactose: f.semLactose,
      semGluten: f.semGluten,
      alergias: f.alergias.trim() || null,
      gestanteOuAmamentando: f.sexo === 'Feminino' && f.gestanteOuAmamentando,
      condicaoSaudeDieta: f.condicaoSaudeDieta,
      historicoTranstornoAlimentar: f.historicoTranstornoAlimentar,
    }

    setEnviando(true)
    try {
      aoSalvar(await salvarPerfil(dados))
    } catch (e) {
      if (e instanceof ErroApi && Object.keys(e.campos).length > 0) {
        setErros(Object.fromEntries(Object.entries(e.campos).map(([campo, msgs]) => [campo, msgs.join(' ')])))
      } else {
        setErroGeral(e instanceof Error ? e.message : 'Algo deu errado. Tente de novo.')
      }
    } finally {
      setEnviando(false)
    }
  }

  return (
    <main className="pagina">
      <header className="pagina__topo">
        <h1>{perfil ? 'Seu perfil' : 'Vamos montar seu plano'}</h1>
        <p className="lema">Essas respostas servem para calcular suas metas e ficam só na sua conta.</p>
      </header>

      <form className="formulario formulario--largo" onSubmit={aoEnviar} noValidate>
        <fieldset className="grupo">
          <legend>Sobre você</legend>

          <Campo rotulo="Data de nascimento" erro={erros.dataNascimento}>
            <input type="date" value={f.dataNascimento} onChange={(e) => mudar('dataNascimento', e.target.value)} required />
          </Campo>

          <div className={`campo${erros.sexo ? ' campo--erro' : ''}`} role="radiogroup" aria-labelledby="rotulo-sexo">
            <span className="campo__rotulo" id="rotulo-sexo">
              Sexo
            </span>
            <div className="opcoes">
              {(['Feminino', 'Masculino'] as const).map((s) => (
                <label key={s} className="opcao">
                  <input type="radio" name="sexo" checked={f.sexo === s} onChange={() => mudar('sexo', s)} />
                  {s}
                </label>
              ))}
            </div>
            {erros.sexo ? (
              <span className="campo__erro">{erros.sexo}</span>
            ) : (
              <span className="campo__dica">Usado só na fórmula do gasto calórico.</span>
            )}
          </div>

          <div className="linha">
            <Campo rotulo="Altura (cm)" erro={erros.alturaCm}>
              <input inputMode="numeric" value={f.alturaCm} onChange={(e) => mudar('alturaCm', e.target.value)} placeholder="170" />
            </Campo>
            <Campo rotulo="Peso (kg)" erro={erros.pesoKg}>
              <input inputMode="decimal" value={f.pesoKg} onChange={(e) => mudar('pesoKg', e.target.value)} placeholder="70,5" />
            </Campo>
          </div>
        </fieldset>

        <fieldset className="grupo">
          <legend>Objetivo e rotina</legend>

          <div className={`campo${erros.objetivo ? ' campo--erro' : ''}`} role="radiogroup" aria-labelledby="rotulo-objetivo">
            <span className="campo__rotulo" id="rotulo-objetivo">
              Objetivo
            </span>
            <div className="opcoes opcoes--grade">
              {OBJETIVOS.map((o) => (
                <label key={o.valor} className="opcao">
                  <input type="radio" name="objetivo" checked={f.objetivo === o.valor} onChange={() => mudar('objetivo', o.valor)} />
                  {o.nome}
                </label>
              ))}
            </div>
            {erros.objetivo && <span className="campo__erro">{erros.objetivo}</span>}
          </div>

          <Campo rotulo="Peso meta (kg, opcional)" erro={erros.pesoMetaKg}>
            <input inputMode="decimal" value={f.pesoMetaKg} onChange={(e) => mudar('pesoMetaKg', e.target.value)} />
          </Campo>

          <Campo
            rotulo="Nível de atividade"
            erro={erros.nivelAtividade}
            dica={NIVEIS.find((n) => n.valor === f.nivelAtividade)?.descricao}
          >
            <select value={f.nivelAtividade} onChange={(e) => mudar('nivelAtividade', e.target.value as NivelAtividade)}>
              <option value="" disabled>
                Escolha…
              </option>
              {NIVEIS.map((n) => (
                <option key={n.valor} value={n.valor}>
                  {n.nome}: {n.descricao.toLowerCase()}
                </option>
              ))}
            </select>
          </Campo>

          <Campo rotulo="Dias de academia por semana" erro={erros.diasAcademiaPorSemana}>
            <select value={f.diasAcademiaPorSemana} onChange={(e) => mudar('diasAcademiaPorSemana', e.target.value)}>
              {[0, 1, 2, 3, 4, 5, 6, 7].map((d) => (
                <option key={d} value={d}>
                  {d === 0 ? 'Não vou à academia' : `${d} dia${d > 1 ? 's' : ''}`}
                </option>
              ))}
            </select>
          </Campo>
        </fieldset>

        <fieldset className="grupo">
          <legend>Alimentação</legend>
          <div className="opcoes opcoes--grade">
            <Marcar rotulo="Vegetariano" marcado={f.vegetariano || f.vegano} desativado={f.vegano} aoMudar={(v) => mudar('vegetariano', v)} />
            <Marcar rotulo="Vegano" marcado={f.vegano} aoMudar={(v) => mudar('vegano', v)} />
            <Marcar rotulo="Sem lactose" marcado={f.semLactose} aoMudar={(v) => mudar('semLactose', v)} />
            <Marcar rotulo="Sem glúten" marcado={f.semGluten} aoMudar={(v) => mudar('semGluten', v)} />
          </div>
          <Campo rotulo="Alergias (opcional)" erro={erros.alergias}>
            <input value={f.alergias} onChange={(e) => mudar('alergias', e.target.value)} maxLength={500} placeholder="Ex.: amendoim, camarão" />
          </Campo>
        </fieldset>

        <fieldset className="grupo">
          <legend>Saúde</legend>
          <p className="campo__dica">
            Se alguma destas valer para você, o Fôlego não monta metas de calorias e indica procurar um profissional.
          </p>
          {f.sexo === 'Feminino' && (
            <Marcar
              rotulo="Estou grávida ou amamentando"
              marcado={f.gestanteOuAmamentando}
              aoMudar={(v) => mudar('gestanteOuAmamentando', v)}
            />
          )}
          <Marcar
            rotulo="Tenho diabetes, doença nos rins, no coração ou outra condição em que o médico orienta minha alimentação"
            marcado={f.condicaoSaudeDieta}
            aoMudar={(v) => mudar('condicaoSaudeDieta', v)}
          />
          <Marcar
            rotulo="Tenho ou já tive transtorno alimentar"
            marcado={f.historicoTranstornoAlimentar}
            aoMudar={(v) => mudar('historicoTranstornoAlimentar', v)}
          />
        </fieldset>

        {erroGeral && (
          <p className="erro" role="alert">
            {erroGeral}
          </p>
        )}
        {Object.keys(erros).length > 0 && !erroGeral && (
          <p className="erro" role="alert">
            Confira os campos marcados.
          </p>
        )}

        <button type="submit" className="botao" disabled={enviando}>
          {enviando ? 'Salvando…' : perfil ? 'Salvar' : 'Ver meu plano'}
        </button>
        {aoCancelar && (
          <button type="button" className="link" onClick={aoCancelar}>
            Cancelar
          </button>
        )}
      </form>

      {aoSair && (
        <button type="button" className="botao botao--secundario botao--centro" onClick={aoSair}>
          Sair da conta
        </button>
      )}
    </main>
  )
}

type MarcarProps = { rotulo: string; marcado: boolean; desativado?: boolean; aoMudar: (marcado: boolean) => void }

function Marcar({ rotulo, marcado, desativado, aoMudar }: MarcarProps) {
  return (
    <label className="opcao opcao--caixa">
      <input type="checkbox" checked={marcado} disabled={desativado} onChange={(e) => aoMudar(e.target.checked)} />
      {rotulo}
    </label>
  )
}
