using System.Security.Claims;
using System.Text.Json;
using Folego.Api.Data;
using Folego.Api.Nutricao;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Auth;

public record ApagarContaRequest(string Senha);

/// <summary>
/// Direitos da LGPD sobre a própria conta: exportar todos os dados (portabilidade) e apagar tudo (eliminação).
/// </summary>
public static class ContaEndpoints
{
    public static void MapConta(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/conta").WithTags("Conta (LGPD)").RequireAuthorization();
        grupo.MapGet("/exportar", ExportarAsync);
        grupo.MapPost("/apagar", ApagarAsync);
    }

    /// <summary>Apaga a conta e todos os dados. Pede a senha de novo para evitar apagar por engano.</summary>
    private static async Task<Results<NoContent, ValidationProblem>> ApagarAsync(
        ApagarContaRequest req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, CancellationToken ct)
    {
        var usuario = await usuarios.GetUserAsync(principal);
        if (Demo.GeradorDemo.EhDemo(usuario))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["conta"] = ["A conta de demonstração não pode ser apagada."],
            });
        }
        if (usuario is null || !await usuarios.CheckPasswordAsync(usuario, req.Senha ?? ""))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["senha"] = ["Senha incorreta."],
            });
        }

        await using var transacao = await db.Database.BeginTransactionAsync(ct);

        // A dupla liga duas contas sem cascata (limite do SQL Server): sai primeiro, com os desafios.
        await db.Parcerias.Where(p => p.UsuarioAId == usuario.Id || p.UsuarioBId == usuario.Id).ExecuteDeleteAsync(ct);

        // O resto (perfil, treinos, diário, hábitos, check-ins, exames…) cai em cascata com a conta.
        var resultado = await usuarios.DeleteAsync(usuario);
        if (!resultado.Succeeded)
            throw new InvalidOperationException("Não foi possível apagar a conta: " + string.Join("; ", resultado.Errors.Select(e => e.Description)));

        await transacao.CommitAsync(ct);
        return TypedResults.NoContent();
    }

    /// <summary>Todos os dados da pessoa num arquivo JSON (do parceiro na dupla, só o nome).</summary>
    private static async Task<IResult> ExportarAsync(
        ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, TimeProvider relogio, CancellationToken ct)
    {
        var usuario = (await usuarios.GetUserAsync(principal))!;
        var id = usuario.Id;

        var parceria = await db.Parcerias.AsNoTracking().Include(p => p.Desafios)
            .FirstOrDefaultAsync(p => p.UsuarioAId == id || p.UsuarioBId == id, ct);
        var parceiro = parceria is null ? null : await usuarios.FindByIdAsync(parceria.Parceiro(id));

        var dados = new
        {
            ExportadoEm = relogio.GetUtcNow(),
            Conta = new { usuario.Nome, usuario.Email, usuario.CriadoEm },
            Perfil = await db.Perfis.AsNoTracking().Where(p => p.UsuarioId == id)
                .Select(p => new
                {
                    p.DataNascimento, p.Sexo, p.AlturaCm, p.PesoKg, p.PesoMetaKg, p.NivelAtividade, p.Objetivo,
                    p.DiasAcademiaPorSemana, p.Vegetariano, p.Vegano, p.SemLactose, p.SemGluten, p.Alergias,
                    p.GestanteOuAmamentando, p.CondicaoSaudeDieta, p.HistoricoTranstornoAlimentar, p.AjusteKcal, p.AtualizadoEm,
                })
                .FirstOrDefaultAsync(ct),
            Checkins = await db.Checkins.AsNoTracking().Where(c => c.UsuarioId == id).OrderBy(c => c.Data)
                .Select(c => new { c.Data, c.PesoKg, c.CinturaCm, c.Observacao }).ToListAsync(ct),
            AjustesDoPlano = await db.AjustesPlano.AsNoTracking().Where(a => a.UsuarioId == id).OrderBy(a => a.Data)
                .Select(a => new { a.Data, a.DeltaKcal, a.AjusteTotalKcal, a.Motivo }).ToListAsync(ct),
            PlanoDeTreino = await db.PlanosTreino.AsNoTracking().Where(p => p.UsuarioId == id)
                .Select(p => new
                {
                    p.Nome, p.DiasPorSemana, p.CriadoEm,
                    Fichas = p.Fichas.OrderBy(f => f.Ordem).Select(f => new
                    {
                        f.Letra, f.Nome,
                        Itens = f.Itens.OrderBy(i => i.Ordem).Select(i => new { i.ExercicioSlug, i.Series, i.RepsMin, i.RepsMax, i.DescansoSeg }),
                    }),
                })
                .FirstOrDefaultAsync(ct),
            Treinos = await db.SessoesTreino.AsNoTracking().Where(s => s.UsuarioId == id).OrderBy(s => s.IniciadaEm)
                .Select(s => new
                {
                    s.LetraFicha, s.NomeFicha, s.IniciadaEm, s.FinalizadaEm,
                    Series = s.Series.OrderBy(x => x.RegistradaEm).Select(x => new { x.ExercicioSlug, x.Ordem, x.CargaKg, x.Repeticoes }),
                })
                .ToListAsync(ct),
            Habitos = await db.RegistrosDiarios.AsNoTracking().Where(r => r.UsuarioId == id).OrderBy(r => r.Data)
                .Select(r => new { r.Data, r.AguaMl, r.SonoHoras, r.Passos }).ToListAsync(ct),
            Diario = (await db.RegistrosAlimentos.AsNoTracking().Where(r => r.UsuarioId == id).OrderBy(r => r.Data).ThenBy(r => r.RegistradoEm)
                    .Select(r => new { r.Data, r.Refeicao, r.AlimentoId, r.Gramas }).ToListAsync(ct))
                .Select(r => new { r.Data, r.Refeicao, Alimento = CatalogoAlimentos.Buscar(r.AlimentoId)?.Nome, r.AlimentoId, r.Gramas }),
            RefeicoesFavoritas = await db.RefeicoesFavoritas.AsNoTracking().Where(f => f.UsuarioId == id)
                .Select(f => new { f.Nome, Itens = f.Itens.OrderBy(i => i.Ordem).Select(i => new { i.AlimentoId, i.Gramas }) }).ToListAsync(ct),
            Economia = new
            {
                Precos = await db.ConfiguracoesEconomia.AsNoTracking().Where(c => c.UsuarioId == id)
                    .Select(c => new { c.MensalidadeAcademia, c.PrecoDelivery, c.CustoRefeicaoCasa }).FirstOrDefaultAsync(ct),
                Suplementos = await db.GastosSuplementos.AsNoTracking().Where(g => g.UsuarioId == id).OrderBy(g => g.Data)
                    .Select(g => new { g.Data, g.Descricao, g.Valor }).ToListAsync(ct),
            },
            Exames = await db.Exames.AsNoTracking().Where(e => e.UsuarioId == id).OrderBy(e => e.Data)
                .Select(e => new
                {
                    e.Data, e.Laboratorio, e.Observacao,
                    Resultados = e.Resultados.Select(r => new { r.Marcador, r.Valor, r.Unidade, r.ReferenciaMin, r.ReferenciaMax }),
                })
                .ToListAsync(ct),
            Conquistas = await db.Conquistas.AsNoTracking().Where(c => c.UsuarioId == id)
                .Select(c => new { c.Codigo, c.ConquistadaEm }).ToListAsync(ct),
            Notificacoes = new
            {
                Preferencias = await db.PreferenciasLembretes.AsNoTracking().Where(p => p.UsuarioId == id)
                    .Select(p => new
                    {
                        p.Agua, p.AguaInicio, p.AguaFim, p.AguaIntervaloHoras, p.Treino, p.TreinoHorario,
                        p.Checkin, p.CheckinDia, p.CheckinHorario,
                    })
                    .FirstOrDefaultAsync(ct),
                // Do aparelho, só o serviço e as datas: o endereço e as chaves não servem fora do Fôlego.
                Aparelhos = (await db.InscricoesPush.AsNoTracking().Where(i => i.UsuarioId == id)
                        .Select(i => new { i.Endpoint, i.CriadaEm, i.UltimoEnvioEm }).ToListAsync(ct))
                    .Select(i => new { Servico = new Uri(i.Endpoint).Host, i.CriadaEm, i.UltimoEnvioEm }),
                LembretesEnviados = await db.LembretesEnviados.AsNoTracking().Where(l => l.UsuarioId == id)
                    .OrderBy(l => l.EnviadoEm).Select(l => new { l.Tipo, l.Data, l.EnviadoEm }).ToListAsync(ct),
            },
            Dupla = parceria is null
                ? null
                : new
                {
                    Parceiro = parceiro?.Nome,
                    Desde = parceria.CriadaEm,
                    Desafios = parceria.Desafios.Select(d => new { d.Tipo, d.Modo, d.Alvo, d.Inicio, d.Fim }),
                },
        };

        var opcoes = new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true };
        opcoes.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
        var json = JsonSerializer.SerializeToUtf8Bytes(dados, opcoes);
        return TypedResults.File(json, "application/json", $"folego-meus-dados-{relogio.GetUtcNow():yyyy-MM-dd}.json");
    }
}
