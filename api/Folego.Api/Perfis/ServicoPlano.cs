using Folego.Api.Comum;
using Folego.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Perfis;

/// <summary>Calcula o plano (Fase 1) a partir do perfil salvo. Usado pelo perfil, pelos hábitos e pelo diário.</summary>
public class ServicoPlano(FolegoDbContext db, TimeProvider relogio)
{
    public Task<Perfil?> PerfilAsync(string usuarioId, CancellationToken ct) =>
        db.Perfis.AsNoTracking().FirstOrDefaultAsync(p => p.UsuarioId == usuarioId, ct);

    public ResultadoPlano Calcular(Perfil perfil) => CalculadoraPlano.Calcular(new DadosCalculo(
        CalculadoraPlano.CalcularIdade(perfil.DataNascimento, Calendario.Hoje(relogio)),
        perfil.Sexo,
        perfil.AlturaCm,
        (double)perfil.PesoKg,
        perfil.NivelAtividade,
        perfil.Objetivo,
        perfil.GestanteOuAmamentando,
        perfil.CondicaoSaudeDieta,
        perfil.HistoricoTranstornoAlimentar,
        perfil.AjusteKcal));

    /// <summary>Plano da pessoa, ou null se ainda não tem perfil.</summary>
    public async Task<ResultadoPlano?> CalcularAsync(string usuarioId, CancellationToken ct) =>
        await PerfilAsync(usuarioId, ct) is { } perfil ? Calcular(perfil) : null;
}
