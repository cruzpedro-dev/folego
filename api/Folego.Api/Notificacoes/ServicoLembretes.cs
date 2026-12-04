using Folego.Api.Comum;
using Folego.Api.Data;
using Folego.Api.Habitos;
using Folego.Api.Perfis;
using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Notificacoes;

public record ResultadoEnvioUsuario(int Enviadas, int Removidas, int Falhas);

public record ResumoLembretes(int Pessoas, int Lembretes, int Enviadas, int Removidas, int Falhas);

/// <summary>
/// Junta as regras, o banco e o envio. <see cref="ProcessarAsync"/> é o disparo: roda a cada poucos minutos
/// (job com horário no Azure; serviço em segundo plano no PC) e manda só o que ainda não foi mandado.
/// </summary>
public class ServicoLembretes(
    FolegoDbContext db, ServicoPush push, ServicoPlano planos, ConfiguracaoPush config, TimeProvider relogio,
    ILogger<ServicoLembretes> log)
{
    /// <summary>Erros seguidos num aparelho (fora 404/410) até a inscrição ser apagada.</summary>
    public const int MaximoFalhasSeguidas = 5;

    /// <summary>Por quanto tempo o histórico de lembretes enviados fica guardado.</summary>
    public const int DiasHistorico = 30;

    public async Task<ResumoLembretes> ProcessarAsync(CancellationToken ct)
    {
        if (!config.Configurado)
        {
            log.LogWarning("Lembretes não processados: faltam as chaves WebPush.");
            return new ResumoLembretes(0, 0, 0, 0, 0);
        }

        var agora = TimeZoneInfo.ConvertTime(relogio.GetUtcNow(), Calendario.FusoBrasil).DateTime;
        var hoje = DateOnly.FromDateTime(agora);
        await db.LembretesEnviados.Where(l => l.Data < hoje.AddDays(-DiasHistorico)).ExecuteDeleteAsync(ct);

        var pessoas = await db.InscricoesPush.Select(i => i.UsuarioId).Distinct().ToListAsync(ct);
        int lembretes = 0, enviadas = 0, removidas = 0, falhas = 0;
        foreach (var usuarioId in pessoas)
        {
            try
            {
                foreach (var lembrete in RegrasLembretes.Avaliar(await SituacaoAsync(usuarioId, agora, ct)))
                {
                    if (!await ReservarAsync(usuarioId, lembrete, hoje, ct)) continue;

                    var tag = lembrete.Tipo.ToString().ToLowerInvariant();
                    var r = await EnviarParaUsuarioAsync(usuarioId, new MensagemPush(lembrete.Titulo, lembrete.Corpo, lembrete.Url, tag), ct);
                    lembretes++;
                    enviadas += r.Enviadas;
                    removidas += r.Removidas;
                    falhas += r.Falhas;
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // Um problema com uma pessoa não impede os lembretes das outras.
                log.LogError(e, "Erro ao processar lembretes de {UsuarioId}.", usuarioId);
                db.ChangeTracker.Clear();
            }
        }

        if (lembretes > 0)
            log.LogInformation("Lembretes: {Lembretes} para {Pessoas} pessoas ({Enviadas} entregues ao serviço de push, {Removidas} aparelhos removidos, {Falhas} falhas).",
                lembretes, pessoas.Count, enviadas, removidas, falhas);
        return new ResumoLembretes(pessoas.Count, lembretes, enviadas, removidas, falhas);
    }

    /// <summary>Manda para todos os aparelhos da pessoa; apaga os que não existem mais.</summary>
    public async Task<ResultadoEnvioUsuario> EnviarParaUsuarioAsync(string usuarioId, MensagemPush mensagem, CancellationToken ct)
    {
        var inscricoes = await db.InscricoesPush.Where(i => i.UsuarioId == usuarioId).ToListAsync(ct);
        int enviadas = 0, removidas = 0, falhas = 0;
        foreach (var inscricao in inscricoes)
        {
            switch (await push.EnviarAsync(inscricao, mensagem, ct))
            {
                case ResultadoEnvio.Enviado:
                    inscricao.UltimoEnvioEm = relogio.GetUtcNow();
                    inscricao.FalhasSeguidas = 0;
                    enviadas++;
                    break;
                case ResultadoEnvio.Expirada:
                    db.InscricoesPush.Remove(inscricao);
                    removidas++;
                    break;
                default:
                    falhas++;
                    if (++inscricao.FalhasSeguidas >= MaximoFalhasSeguidas)
                    {
                        db.InscricoesPush.Remove(inscricao);
                        removidas++;
                    }
                    break;
            }
        }
        await db.SaveChangesAsync(ct);
        return new ResultadoEnvioUsuario(enviadas, removidas, falhas);
    }

    /// <summary>Os números do dia que as regras precisam.</summary>
    public async Task<SituacaoLembretes> SituacaoAsync(string usuarioId, DateTime agora, CancellationToken ct)
    {
        var hoje = DateOnly.FromDateTime(agora);
        var preferencias = await db.PreferenciasLembretes.AsNoTracking().FirstOrDefaultAsync(p => p.UsuarioId == usuarioId, ct)
            ?? new PreferenciasLembretes { UsuarioId = usuarioId };

        var aguaHoje = await db.RegistrosDiarios.Where(r => r.UsuarioId == usuarioId && r.Data == hoje)
            .Select(r => (int?)r.AguaMl).FirstOrDefaultAsync(ct) ?? 0;
        var metas = await HabitosEndpoints.MetasAsync(planos, usuarioId, ct);

        var treinosPorSemana = await db.PlanosTreino.Where(p => p.UsuarioId == usuarioId)
            .Select(p => (int?)p.DiasPorSemana).FirstOrDefaultAsync(ct);

        var diasDesdeSegunda = ((int)agora.DayOfWeek + 6) % 7;
        var segunda = hoje.AddDays(-diasDesdeSegunda);
        var desde = InicioDoDia(diasDesdeSegunda == 0 ? hoje.AddDays(-1) : segunda); // inclui ontem na segunda
        var sessoes = (await db.SessoesTreino.Where(s => s.UsuarioId == usuarioId && s.IniciadaEm >= desde)
                .Select(s => new { s.IniciadaEm, Terminada = s.FinalizadaEm != null }).ToListAsync(ct))
            .Select(s => new { Dia = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(s.IniciadaEm, Calendario.FusoBrasil).DateTime), s.Terminada })
            .ToList();

        var perfil = await db.Perfis.AnyAsync(p => p.UsuarioId == usuarioId, ct);
        var ultimoCheckin = await db.Checkins.Where(c => c.UsuarioId == usuarioId)
            .OrderByDescending(c => c.Data).Select(c => (DateOnly?)c.Data).FirstOrDefaultAsync(ct);

        return new SituacaoLembretes(
            agora, preferencias, aguaHoje, metas.AguaMl, treinosPorSemana,
            TreinosNaSemana: sessoes.Count(s => s.Terminada && s.Dia >= segunda),
            TreinouHoje: sessoes.Any(s => s.Dia == hoje),
            TreinouOntem: sessoes.Any(s => s.Terminada && s.Dia == hoje.AddDays(-1)),
            perfil, ultimoCheckin);
    }

    /// <summary>Grava o lembrete antes de mandar. Se já existe (outro disparo chegou antes), não manda de novo.</summary>
    private async Task<bool> ReservarAsync(string usuarioId, Lembrete lembrete, DateOnly hoje, CancellationToken ct)
    {
        if (await db.LembretesEnviados.AnyAsync(l => l.UsuarioId == usuarioId && l.Tipo == lembrete.Tipo
                                                       && l.Data == hoje && l.Janela == lembrete.Janela, ct))
            return false;

        var registro = new LembreteEnviado
        {
            UsuarioId = usuarioId, Tipo = lembrete.Tipo, Data = hoje, Janela = lembrete.Janela, EnviadoEm = relogio.GetUtcNow(),
        };
        db.LembretesEnviados.Add(registro);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            db.Entry(registro).State = EntityState.Detached;
            return false;
        }
    }

    private static DateTimeOffset InicioDoDia(DateOnly dia)
    {
        var data = dia.ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(data, Calendario.FusoBrasil.GetUtcOffset(data));
    }
}
