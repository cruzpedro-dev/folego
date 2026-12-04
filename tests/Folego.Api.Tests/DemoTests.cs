using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Folego.Api.Data;
using Folego.Api.Demo;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Folego.Api.Tests;

/// <summary>Fábrica com a demonstração ligada.</summary>
public class FabricaApiComDemo : FabricaApi
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Demo:Habilitado", "true");
    }
}

/// <summary>Perfil de demonstração: dados gerados com as regras reais e entrada sem senha.</summary>
public class DemoTests(FabricaApiComDemo fabrica) : IClassFixture<FabricaApiComDemo>
{
    private static DateOnly Hoje =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")).DateTime);

    private async Task<HttpClient> EntrarNaDemoAsync()
    {
        using (var escopo = fabrica.Services.CreateScope())
            await GeradorDemo.CriarAsync(escopo.ServiceProvider, Hoje);

        var c = fabrica.CreateClient();
        var entrada = await c.PostAsync("/api/auth/demo", null);
        Assert.Equal(HttpStatusCode.OK, entrada.StatusCode);
        var token = (await entrada.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c;
    }

    [Fact]
    public async Task Demo_tem_oito_semanas_de_dados_coerentes()
    {
        using var escopo = fabrica.Services.CreateScope();
        var usuario = await GeradorDemo.CriarAsync(escopo.ServiceProvider, Hoje);
        var db = escopo.ServiceProvider.GetRequiredService<FolegoDbContext>();
        var id = usuario.Id;

        var sessoes = await db.SessoesTreino.CountAsync(s => s.UsuarioId == id && s.FinalizadaEm != null);
        Assert.InRange(sessoes, 22, 34); // ~4 por semana, com faltas
        Assert.InRange(await db.Checkins.CountAsync(c => c.UsuarioId == id), 8, 9);
        Assert.InRange(await db.RegistrosAlimentos.Where(r => r.UsuarioId == id).Select(r => r.Data).Distinct().CountAsync(), 40, 57);
        Assert.Equal(57, await db.RegistrosDiarios.CountAsync(r => r.UsuarioId == id));
        Assert.Equal(2, await db.Exames.CountAsync(e => e.UsuarioId == id));

        // A carga subiu pela progressão (supino no primeiro e no último treino em que aparece).
        var supino = await db.SeriesRegistradas.Where(s => s.SessaoTreino!.UsuarioId == id && s.ExercicioSlug == "supino-reto-barra")
            .OrderBy(s => s.RegistradaEm).Select(s => s.CargaKg).ToListAsync();
        Assert.True(supino[^1] > supino[0], $"supino {supino[0]} → {supino[^1]}");

        // O plano adaptativo rodou nos check-ins (perda rápida no começo → +150 kcal).
        Assert.True(await db.AjustesPlano.AnyAsync(a => a.UsuarioId == id && a.DeltaKcal > 0));
    }

    [Fact]
    public async Task Criar_de_novo_substitui_a_demo_anterior()
    {
        using var escopo = fabrica.Services.CreateScope();
        var primeira = await GeradorDemo.CriarAsync(escopo.ServiceProvider, Hoje);
        var segunda = await GeradorDemo.CriarAsync(escopo.ServiceProvider, Hoje);
        var db = escopo.ServiceProvider.GetRequiredService<FolegoDbContext>();

        Assert.NotEqual(primeira.Id, segunda.Id);
        Assert.Equal(1, await db.Users.CountAsync(u => u.Email == GeradorDemo.Email));
        Assert.False(await db.SessoesTreino.AnyAsync(s => s.UsuarioId == primeira.Id));
    }

    [Fact]
    public async Task Entrar_como_demonstracao_e_ver_os_dados()
    {
        var c = await EntrarNaDemoAsync();

        var eu = await c.GetFromJsonAsync<JsonElement>("/api/auth/eu");
        Assert.Equal(GeradorDemo.Nome, eu.GetProperty("nome").GetString());

        var progresso = await c.GetFromJsonAsync<JsonElement>("/api/progresso");
        Assert.True(progresso.GetProperty("pontos").GetInt32() > 1000);
        Assert.Contains(progresso.GetProperty("conquistas").EnumerateArray(),
            x => x.GetProperty("codigo").GetString() == "treinos-10" && x.GetProperty("conquistada").GetBoolean());

        var orientacoes = await c.GetFromJsonAsync<JsonElement>("/api/exames/orientacoes");
        Assert.Contains(orientacoes.GetProperty("orientacoes").EnumerateArray(), o => o.GetProperty("marcador").GetString() == "ferritina");

        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/resumo-semanal?semana=anterior")).StatusCode);
    }

    [Fact]
    public async Task Demo_nao_pode_ser_apagada_nem_formar_dupla()
    {
        var c = await EntrarNaDemoAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/conta/apagar", new { senha = "qualquer" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsync("/api/casal/convite", null)).StatusCode);
    }
}

public class DemoDesligadaTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    [Fact]
    public async Task Sem_configuracao_a_demo_fica_indisponivel()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await fabrica.CreateClient().PostAsync("/api/auth/demo", null)).StatusCode);
    }
}
