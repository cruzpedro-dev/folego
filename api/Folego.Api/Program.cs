using Folego.Api.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Banco: LocalDB no PC (appsettings.Development.json); Azure SQL em produção (variável secreta).
var connectionString = builder.Configuration.GetConnectionString("Folego")
    ?? throw new InvalidOperationException("Falta a connection string 'Folego'.");
builder.Services.AddDbContext<FolegoDbContext>(options => options.UseSqlServer(connectionString));

builder.Services.AddOpenApi();

// /health: a API está de pé. /health/ready: a API consegue falar com o banco.
builder.Services.AddHealthChecks()
    .AddDbContextCheck<FolegoDbContext>("banco", tags: ["ready"]);

// O PWA roda em outro endereço (Vite no PC, GitHub Pages em produção).
var origensPermitidas = builder.Configuration.GetSection("Cors:Origens").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(origensPermitidas).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseCors();

app.MapHealthChecks("/health", new() { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new() { Predicate = check => check.Tags.Contains("ready") });

app.MapGet("/api/status", () => new { app = "Fôlego", versao = "0.1.0" })
    .WithName("Status");

app.Run();

// Deixa os testes de integração (WebApplicationFactory) enxergarem o Program.
public partial class Program;
