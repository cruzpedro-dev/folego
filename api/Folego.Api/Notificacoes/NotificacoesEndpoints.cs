using System.Security.Claims;
using System.Security.Cryptography;
using Folego.Api.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Notificacoes;

public record ChavesInscricao(string? P256dh, string? Auth);

/// <summary>O mesmo formato do PushSubscription.toJSON() do navegador.</summary>
public record InscricaoRequest(string? Endpoint, ChavesInscricao? Keys);

public record RemoverInscricaoRequest(string? Endpoint);

public record PreferenciasDto(
    bool Agua, TimeOnly AguaInicio, TimeOnly AguaFim, int AguaIntervaloHoras,
    bool Treino, TimeOnly TreinoHorario,
    bool Checkin, DayOfWeek CheckinDia, TimeOnly CheckinHorario);

public record EstadoNotificacoes(bool Configurado, string? ChavePublica, int Aparelhos, PreferenciasDto Preferencias);

public record ResultadoTeste(int Enviadas, int Removidas, int Falhas);

/// <summary>Notificações Web Push: inscrição dos aparelhos, preferências dos lembretes e envio de teste.</summary>
public static class NotificacoesEndpoints
{
    /// <summary>Aparelhos por pessoa; o mais antigo sai quando passa disso.</summary>
    public const int MaximoAparelhos = 10;

    public const string ComandoGerarChaves = "gerar-chaves-push";

    public const string ComandoProcessar = "processar-lembretes";

    public static void MapNotificacoes(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/notificacoes").WithTags("Notificações").RequireAuthorization();
        grupo.MapGet("", EstadoAsync);
        grupo.MapPut("/preferencias", SalvarPreferenciasAsync);
        grupo.MapPost("/inscricoes", InscreverAsync);
        grupo.MapPost("/inscricoes/remover", RemoverAsync);
        grupo.MapPost("/teste", TestarAsync);
    }

    private static string Id(ClaimsPrincipal principal) => principal.FindFirstValue(ClaimTypes.NameIdentifier)!;

    private static async Task<EstadoNotificacoes> EstadoAsync(
        ClaimsPrincipal principal, FolegoDbContext db, ConfiguracaoPush config, CancellationToken ct)
    {
        var id = Id(principal);
        var preferencias = await db.PreferenciasLembretes.AsNoTracking().FirstOrDefaultAsync(p => p.UsuarioId == id, ct)
            ?? new PreferenciasLembretes { UsuarioId = id };
        return new EstadoNotificacoes(
            config.Configurado, config.Vapid?.ChavePublica,
            await db.InscricoesPush.CountAsync(i => i.UsuarioId == id, ct),
            ParaDto(preferencias));
    }

    private static async Task<Results<Ok<PreferenciasDto>, ValidationProblem>> SalvarPreferenciasAsync(
        PreferenciasDto req, ClaimsPrincipal principal, FolegoDbContext db, TimeProvider relogio, CancellationToken ct)
    {
        var erros = new Dictionary<string, string[]>();
        if (req.AguaIntervaloHoras is < 1 or > 4)
            erros["aguaIntervaloHoras"] = ["Escolha de 1 a 4 horas."];
        else if (req.AguaFim - req.AguaInicio < TimeSpan.FromHours(req.AguaIntervaloHoras) || req.AguaFim <= req.AguaInicio)
            erros["aguaFim"] = ["O fim precisa ser pelo menos um intervalo depois do início."];
        if (!Enum.IsDefined(req.CheckinDia))
            erros["checkinDia"] = ["Dia inválido."];
        if (erros.Count > 0) return TypedResults.ValidationProblem(erros);

        var id = Id(principal);
        var p = await db.PreferenciasLembretes.FirstOrDefaultAsync(x => x.UsuarioId == id, ct);
        if (p is null)
        {
            p = new PreferenciasLembretes { UsuarioId = id };
            db.PreferenciasLembretes.Add(p);
        }

        // Minutos cheios: o disparo roda de minuto em minuto, segundos não fazem sentido.
        static TimeOnly Minuto(TimeOnly t) => new(t.Hour, t.Minute);
        p.Agua = req.Agua;
        p.AguaInicio = Minuto(req.AguaInicio);
        p.AguaFim = Minuto(req.AguaFim);
        p.AguaIntervaloHoras = req.AguaIntervaloHoras;
        p.Treino = req.Treino;
        p.TreinoHorario = Minuto(req.TreinoHorario);
        p.Checkin = req.Checkin;
        p.CheckinDia = req.CheckinDia;
        p.CheckinHorario = Minuto(req.CheckinHorario);
        p.AtualizadoEm = relogio.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(ParaDto(p));
    }

    /// <summary>Guarda o aparelho. O mesmo endereço em outra conta (trocou de conta no celular) passa para esta.</summary>
    private static async Task<Results<Ok<EstadoNotificacoes>, ValidationProblem, ProblemHttpResult>> InscreverAsync(
        InscricaoRequest req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db,
        ConfiguracaoPush config, TimeProvider relogio, CancellationToken ct)
    {
        if (!config.Configurado)
            return TypedResults.Problem("As notificações não estão configuradas neste servidor.", statusCode: StatusCodes.Status503ServiceUnavailable);
        if (Demo.GeradorDemo.EhDemo(await usuarios.GetUserAsync(principal)))
            return TypedResults.Problem("A demonstração é compartilhada e não recebe notificações.", statusCode: StatusCodes.Status409Conflict);

        var erros = new Dictionary<string, string[]>();
        if (req.Endpoint is not { Length: <= 800 } || !config.EnderecoPermitido(req.Endpoint))
            erros["endpoint"] = ["Endereço de push inválido ou de um serviço não suportado."];
        if (!ChaveValida(req.Keys?.P256dh))
            erros["keys.p256dh"] = ["Chave do navegador inválida."];
        if (Base64Url.TentarDecodificar(req.Keys?.Auth) is not { Length: 16 })
            erros["keys.auth"] = ["Segredo auth inválido."];
        if (erros.Count > 0) return TypedResults.ValidationProblem(erros);

        var id = Id(principal);
        var inscricao = await db.InscricoesPush.FirstOrDefaultAsync(i => i.Endpoint == req.Endpoint, ct);
        if (inscricao is null)
        {
            inscricao = new InscricaoPush { UsuarioId = id, Endpoint = req.Endpoint!, P256dh = "", Auth = "", CriadaEm = relogio.GetUtcNow() };
            db.InscricoesPush.Add(inscricao);
        }
        inscricao.UsuarioId = id;
        inscricao.P256dh = req.Keys!.P256dh!.Trim();
        inscricao.Auth = req.Keys.Auth!.Trim();
        inscricao.FalhasSeguidas = 0;
        await db.SaveChangesAsync(ct);

        var antigas = await db.InscricoesPush.Where(i => i.UsuarioId == id)
            .OrderByDescending(i => i.CriadaEm).ThenByDescending(i => i.Id).Skip(MaximoAparelhos).ToListAsync(ct);
        if (antigas.Count > 0)
        {
            db.InscricoesPush.RemoveRange(antigas);
            await db.SaveChangesAsync(ct);
        }

        return TypedResults.Ok(await EstadoAsync(principal, db, config, ct));
    }

    private static async Task<NoContent> RemoverAsync(
        RemoverInscricaoRequest req, ClaimsPrincipal principal, FolegoDbContext db, CancellationToken ct)
    {
        var id = Id(principal);
        await db.InscricoesPush.Where(i => i.UsuarioId == id && i.Endpoint == req.Endpoint).ExecuteDeleteAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<ResultadoTeste>, ProblemHttpResult>> TestarAsync(
        ClaimsPrincipal principal, FolegoDbContext db, ConfiguracaoPush config, ServicoLembretes lembretes, CancellationToken ct)
    {
        if (!config.Configurado)
            return TypedResults.Problem("As notificações não estão configuradas neste servidor.", statusCode: StatusCodes.Status503ServiceUnavailable);

        var id = Id(principal);
        if (!await db.InscricoesPush.AnyAsync(i => i.UsuarioId == id, ct))
            return TypedResults.Problem("Nenhum aparelho com notificações ativadas.", statusCode: StatusCodes.Status409Conflict);

        var r = await lembretes.EnviarParaUsuarioAsync(id,
            new MensagemPush("Fôlego", "As notificações estão funcionando neste aparelho.", "/", "teste"), ct);
        return TypedResults.Ok(new ResultadoTeste(r.Enviadas, r.Removidas, r.Falhas));
    }

    /// <summary>Chave pública P-256 válida (65 bytes, ponto que está na curva).</summary>
    private static bool ChaveValida(string? p256dh)
    {
        if (Base64Url.TentarDecodificar(p256dh) is not { Length: 65 } bytes) return false;
        try
        {
            using var chave = CriptografiaPush.ImportarChavePublica(bytes);
            return true;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private static PreferenciasDto ParaDto(PreferenciasLembretes p) => new(
        p.Agua, p.AguaInicio, p.AguaFim, p.AguaIntervaloHoras, p.Treino, p.TreinoHorario, p.Checkin, p.CheckinDia, p.CheckinHorario);

    // --- Comandos de terminal ---------------------------------------------------------------------

    /// <summary>dotnet run --project api/Folego.Api -- gerar-chaves-push</summary>
    public static int GerarChaves()
    {
        var (publica, privada) = Vapid.GerarChaves();
        Console.WriteLine("Chaves VAPID novas. A privada é segredo: nunca no código nem no GitHub.");
        Console.WriteLine();
        Console.WriteLine("No PC (user-secrets, fora do repositório):");
        Console.WriteLine($"  dotnet user-secrets --project api/Folego.Api set WebPush:ChavePublica {publica}");
        Console.WriteLine($"  dotnet user-secrets --project api/Folego.Api set WebPush:ChavePrivada {privada}");
        Console.WriteLine();
        Console.WriteLine("No Azure: variáveis secretas WebPush__ChavePublica e WebPush__ChavePrivada.");
        Console.WriteLine("Trocar as chaves invalida as inscrições: cada aparelho precisa ativar de novo.");
        return 0;
    }

    /// <summary>dotnet Folego.Api.dll processar-lembretes (o job com horário no Azure roda isto e sai).</summary>
    public static async Task<int> ProcessarAsync(IServiceProvider servicos)
    {
        using var escopo = servicos.CreateScope();
        var resumo = await escopo.ServiceProvider.GetRequiredService<ServicoLembretes>().ProcessarAsync(CancellationToken.None);
        Console.WriteLine($"Lembretes: {resumo.Lembretes} para {resumo.Pessoas} pessoas com aparelho; " +
                          $"{resumo.Enviadas} entregues, {resumo.Removidas} aparelhos removidos, {resumo.Falhas} falhas.");
        return 0;
    }
}

/// <summary>
/// No PC (ou num servidor sempre ligado), roda o disparo sozinho de tempos em tempos. No Azure Container Apps a API
/// desliga sem uso, então lá quem roda é um job com horário ("processar-lembretes") e isto fica desligado.
/// </summary>
public sealed class LembretesEmSegundoPlano(IServiceProvider servicos, IConfiguration config, ILogger<LembretesEmSegundoPlano> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var intervalo = TimeSpan.FromMinutes(Math.Max(1, config.GetValue("Lembretes:IntervaloMinutos", 1)));
        using var timer = new PeriodicTimer(intervalo);
        do
        {
            try
            {
                using var escopo = servicos.CreateScope();
                await escopo.ServiceProvider.GetRequiredService<ServicoLembretes>().ProcessarAsync(ct);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogError(e, "Erro no disparo dos lembretes.");
            }
        } while (await timer.WaitForNextTickAsync(ct));
    }
}
