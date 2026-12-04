using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Folego.Api.Auth;
using Folego.Api.Comum;
using Folego.Api.Data;
using Folego.Api.Demo;
using Folego.Api.Economia;
using Folego.Api.Engajamento;
using Folego.Api.Exames;
using Folego.Api.Habitos;
using Folego.Api.Notificacoes;
using Folego.Api.Nutricao;
using Folego.Api.Perfis;
using Folego.Api.Treinos;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Banco: LocalDB no PC (appsettings.Development.json); Azure SQL em produção (variável secreta).
// A connection string é lida na hora de usar o banco, para os testes poderem trocar por outra.
builder.Services.AddDbContext<FolegoDbContext>((servicos, options) =>
{
    var connectionString = servicos.GetRequiredService<IConfiguration>().GetConnectionString("Folego")
        ?? throw new InvalidOperationException("Falta a connection string 'Folego'.");
    options.UseSqlServer(connectionString);
});

// Chaves dos tokens no banco: o contêiner é recriado a cada deploy e desliga sem uso.
builder.Services.AddDataProtection()
    .SetApplicationName("Folego")
    .PersistKeysToDbContext<FolegoDbContext>();

// Contas: ASP.NET Identity com token Bearer (sem cookie).
builder.Services.AddAuthentication(IdentityConstants.BearerScheme)
    .AddBearerToken(IdentityConstants.BearerScheme);
builder.Services.AddAuthorization();
builder.Services.AddIdentityCore<Usuario>(options =>
    {
        options.User.RequireUniqueEmail = true;

        // Senha: comprimento vale mais que regra de símbolo (recomendação do NIST).
        options.Password.RequiredLength = 10;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;

        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddEntityFrameworkStores<FolegoDbContext>()
    .AddSignInManager()
    .AddErrorDescriber<ErrosIdentityEmPortugues>();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ServicoConvites>();
builder.Services.AddScoped<ServicoTreino>();
builder.Services.AddScoped<ServicoPlano>();
builder.Services.AddScoped<ServicoMetricas>();
builder.Services.AddScoped<ServicoProgresso>();

// Notificações Web Push. Sem as chaves (WebPush:ChavePublica/ChavePrivada), ficam desligadas.
builder.Services.AddSingleton<ConfiguracaoPush>();
builder.Services.AddHttpClient<ServicoPush>(http => http.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddScoped<ServicoLembretes>();
if (builder.Configuration.GetValue("Lembretes:RodarNaApi", false))
    builder.Services.AddHostedService<LembretesEmSegundoPlano>();

// Enums em texto no JSON ("Emagrecer" em vez de 0).
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

// /health: a API está de pé. /health/ready: a API consegue falar com o banco.
builder.Services.AddHealthChecks()
    .AddDbContextCheck<FolegoDbContext>("banco", tags: ["ready"]);

// Limite de tentativas em entrar/cadastrar/renovar, por IP (além do bloqueio de 5 senhas erradas do Identity).
var tentativasPorMinuto = builder.Configuration.GetValue("Seguranca:TentativasAuthPorMinuto", 10);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(AuthEndpoints.PoliticaLimite, contexto => RateLimitPartition.GetFixedWindowLimiter(
        contexto.Connection.RemoteIpAddress?.ToString() ?? "sem-ip",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = tentativasPorMinuto, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

// Em produção a API fica atrás do proxy do Azure Container Apps: o IP real vem no X-Forwarded-For.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// O PWA roda em outro endereço (Vite no PC, GitHub Pages em produção).
var origensPermitidas = builder.Configuration.GetSection("Cors:Origens").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(origensPermitidas).AllowAnyHeader().AllowAnyMethod()));

// dotnet run --project api/Folego.Api -- gerar-chaves-push (não precisa de banco)
if (args is [NotificacoesEndpoints.ComandoGerarChaves, ..])
{
    Environment.ExitCode = NotificacoesEndpoints.GerarChaves();
    return;
}

var app = builder.Build();

// dotnet Folego.Api.dll migrar: o deploy roda isto (job no Azure) antes de trocar a versão da API.
if (args is [ComandoMigrar.Nome, ..])
{
    Environment.ExitCode = await ComandoMigrar.ExecutarAsync(app.Services);
    return;
}

if (app.Environment.IsDevelopment())
{
    // No PC, o banco local acompanha o código sozinho. Em produção, quem migra é o deploy (comando migrar).
    using var escopo = app.Services.CreateScope();
    await escopo.ServiceProvider.GetRequiredService<FolegoDbContext>().Database.MigrateAsync();
}

// dotnet run --project api/Folego.Api -- criar-convite [email] [dias]
if (args is [ComandoCriarConvite.Nome, .. var argumentos])
{
    Environment.ExitCode = await ComandoCriarConvite.ExecutarAsync(app.Services, argumentos);
    return;
}

// dotnet Folego.Api.dll processar-lembretes (job com horário no Azure: roda uma vez e sai)
if (args is [NotificacoesEndpoints.ComandoProcessar, ..])
{
    Environment.ExitCode = await NotificacoesEndpoints.ProcessarAsync(app.Services);
    return;
}

// dotnet run --project api/Folego.Api -- criar-demo
if (args is [DemoEndpoints.NomeComando, ..])
{
    Environment.ExitCode = await DemoEndpoints.ExecutarComandoAsync(app.Services);
    return;
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseForwardedHeaders();
app.UseHttpsRedirection();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health", new() { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new() { Predicate = check => check.Tags.Contains("ready") });

app.MapGet("/api/status", () => new { app = "Fôlego", versao = "0.1.0" })
    .WithName("Status");

app.MapAuth();
app.MapPerfil();
app.MapCheckins();
app.MapTreino();
app.MapHabitos();
app.MapNutricao();
app.MapReceitas();
app.MapCalendario();
app.MapEconomia();
app.MapEngajamento();
app.MapCasal();
app.MapExames();
app.MapNotificacoes();
app.MapConta();
app.MapDemo();

app.Run();

// Deixa os testes de integração (WebApplicationFactory) enxergarem o Program.
public partial class Program;
