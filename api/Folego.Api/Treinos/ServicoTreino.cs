using Folego.Api.Comum;
using Folego.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Treinos;

/// <summary>Monta as respostas do treino (plano, próxima ficha, sessão com sugestões de carga).</summary>
public class ServicoTreino(FolegoDbContext db, TimeProvider relogio)
{
    public Task<PlanoTreino?> CarregarPlanoAsync(string usuarioId, CancellationToken ct) =>
        db.PlanosTreino
            .Include(p => p.Fichas.OrderBy(f => f.Ordem))
            .ThenInclude(f => f.Itens.OrderBy(i => i.Ordem))
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.UsuarioId == usuarioId, ct);

    public Task<SessaoTreino?> SessaoEmAndamentoAsync(string usuarioId, CancellationToken ct) =>
        db.SessoesTreino.FirstOrDefaultAsync(s => s.UsuarioId == usuarioId && s.FinalizadaEm == null, ct);

    public async Task<PlanoTreinoResposta> MontarPlanoAsync(PlanoTreino plano, CancellationToken ct)
    {
        var emAndamento = await SessaoEmAndamentoAsync(plano.UsuarioId, ct);

        // Próxima ficha: a seguinte à do último treino terminado deste plano; se não houver, a primeira.
        var idsFichas = plano.Fichas.Select(f => f.Id).ToList();
        var ultimaFichaId = await db.SessoesTreino
            .Where(s => s.UsuarioId == plano.UsuarioId && s.FinalizadaEm != null
                && s.FichaTreinoId != null && idsFichas.Contains(s.FichaTreinoId.Value))
            .OrderByDescending(s => s.FinalizadaEm)
            .Select(s => s.FichaTreinoId)
            .FirstOrDefaultAsync(ct);
        var indiceUltima = plano.Fichas.FindIndex(f => f.Id == ultimaFichaId);
        var proxima = plano.Fichas.Count == 0 ? null : plano.Fichas[(indiceUltima + 1) % plano.Fichas.Count];

        var inicioSemana = Calendario.InicioDaSemana(relogio);
        var feitosNaSemana = await db.SessoesTreino
            .CountAsync(s => s.UsuarioId == plano.UsuarioId && s.FinalizadaEm != null && s.IniciadaEm >= inicioSemana, ct);

        return new PlanoTreinoResposta(
            plano.Id,
            plano.Nome,
            plano.Descricao,
            plano.DiasPorSemana,
            plano.CriadoEm,
            proxima?.Id,
            emAndamento?.Id,
            new SemanaResposta(feitosNaSemana, plano.DiasPorSemana),
            plano.Fichas.Select(f => new FichaResposta(
                f.Id, f.Letra, f.Nome,
                f.Itens.Select(ParaResposta).ToList())).ToList());
    }

    public static ItemFichaResposta ParaResposta(ItemFicha i) => new(
        i.Id, i.Ordem, ExercicioResumo.De(CatalogoExercicios.Obter(i.ExercicioSlug)),
        i.Series, i.RepsMin, i.RepsMax, i.DescansoSeg);

    public async Task<SessaoResposta> MontarSessaoAsync(SessaoTreino sessao, CancellationToken ct)
    {
        var series = await db.SeriesRegistradas
            .Where(s => s.SessaoTreinoId == sessao.Id)
            .OrderBy(s => s.RegistradaEm).ThenBy(s => s.Id)
            .ToListAsync(ct);

        var itens = sessao.FichaTreinoId is { } fichaId
            ? await db.ItensFicha.Where(i => i.FichaTreinoId == fichaId).OrderBy(i => i.Ordem).ToListAsync(ct)
            : [];

        // Exercícios da ficha, na ordem, mais os que a pessoa registrou fora da ficha.
        var slugs = itens.Select(i => i.ExercicioSlug)
            .Concat(series.Select(s => s.ExercicioSlug))
            .Distinct()
            .Where(slug => CatalogoExercicios.Buscar(slug) is not null)
            .ToList();

        var historico = await UltimaVezAsync(sessao.UsuarioId, sessao.Id, slugs, ct);

        var exercicios = slugs.Select(slug =>
        {
            var exercicio = CatalogoExercicios.Obter(slug);
            var item = itens.FirstOrDefault(i => i.ExercicioSlug == slug);
            var padrao = GeradorTreino.Prescrever(exercicio, Perfis.Objetivo.Manter);
            var (qtdSeries, repsMin, repsMax, descanso) = item is not null
                ? (item.Series, item.RepsMin, item.RepsMax, item.DescansoSeg)
                : (padrao.Series, padrao.RepsMin, padrao.RepsMax, padrao.DescansoSeg);

            var (data, ultima) = historico.GetValueOrDefault(slug, (null, []));

            return new ExercicioSessao(
                ExercicioResumo.De(exercicio),
                item?.Id,
                qtdSeries,
                repsMin,
                repsMax,
                descanso,
                ProgressaoCarga.Sugerir(exercicio, qtdSeries, repsMin, repsMax, ultima),
                data,
                ultima,
                series.Where(s => s.ExercicioSlug == slug).Select(ParaResposta).ToList());
        }).ToList();

        return new SessaoResposta(sessao.Id, sessao.FichaTreinoId, sessao.LetraFicha, sessao.NomeFicha,
            sessao.IniciadaEm, sessao.FinalizadaEm, exercicios);
    }

    public static SerieResposta ParaResposta(SerieRegistrada s) =>
        new(s.Id, s.ExercicioSlug, s.Ordem, s.CargaKg, s.Repeticoes, s.RegistradaEm);

    /// <summary>Para cada exercício, as séries do último treino terminado em que ele apareceu.</summary>
    private async Task<Dictionary<string, (DateTimeOffset? Data, IReadOnlyList<SerieFeita> Series)>> UltimaVezAsync(
        string usuarioId, int sessaoAtualId, List<string> slugs, CancellationToken ct)
    {
        var ultimas = await db.SeriesRegistradas
            .Where(s => slugs.Contains(s.ExercicioSlug)
                && s.SessaoTreinoId != sessaoAtualId
                && s.SessaoTreino!.UsuarioId == usuarioId
                && s.SessaoTreino.FinalizadaEm != null)
            .GroupBy(s => s.ExercicioSlug)
            .Select(g => new { Slug = g.Key, SessaoId = g.Max(s => s.SessaoTreinoId) })
            .ToListAsync(ct);

        if (ultimas.Count == 0)
            return [];

        var idsSessoes = ultimas.Select(u => u.SessaoId).Distinct().ToList();
        var series = await db.SeriesRegistradas
            .Where(s => idsSessoes.Contains(s.SessaoTreinoId) && slugs.Contains(s.ExercicioSlug))
            .OrderBy(s => s.Ordem)
            .Select(s => new { s.SessaoTreinoId, s.ExercicioSlug, s.CargaKg, s.Repeticoes, s.SessaoTreino!.IniciadaEm })
            .ToListAsync(ct);

        return ultimas.ToDictionary(
            u => u.Slug,
            u =>
            {
                var daSessao = series.Where(s => s.SessaoTreinoId == u.SessaoId && s.ExercicioSlug == u.Slug).ToList();
                return ((DateTimeOffset?)daSessao.FirstOrDefault()?.IniciadaEm,
                    (IReadOnlyList<SerieFeita>)daSessao.Select(s => new SerieFeita(s.CargaKg, s.Repeticoes)).ToList());
            });
    }

}
