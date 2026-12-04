using System.Security.Cryptography;
using Folego.Api.Data;
using Folego.Api.Economia;
using Folego.Api.Exames;
using Folego.Api.Habitos;
using Folego.Api.Nutricao;
using Folego.Api.Perfis;
using Folego.Api.Treinos;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Demo;

/// <summary>
/// Perfil de demonstração (fictício) com 8 semanas de histórico, para recrutadores e para desenhar o visual com dados
/// realistas. Os dados são gerados com as regras reais do app (progressão de carga, plano adaptativo, cardápio).
/// O e-mail usa o domínio reservado <c>.invalid</c>: não existe de verdade.
/// </summary>
public static class GeradorDemo
{
    public const string Email = "demo@folego.invalid";
    public const string Nome = "Alex Demo";
    public const int Semanas = 8;

    public static bool EhDemo(Usuario? u) => u?.Email == Email;

    public static async Task<Usuario> CriarAsync(IServiceProvider servicos, DateOnly hoje, CancellationToken ct = default)
    {
        var db = servicos.GetRequiredService<FolegoDbContext>();
        var usuarios = servicos.GetRequiredService<UserManager<Usuario>>();
        var rnd = new Random(42); // sempre os mesmos dados (a partir de "hoje")

        // Recria do zero.
        if (await usuarios.FindByEmailAsync(Email) is { } antigo)
        {
            await db.Parcerias.Where(p => p.UsuarioAId == antigo.Id || p.UsuarioBId == antigo.Id).ExecuteDeleteAsync(ct);
            await usuarios.DeleteAsync(antigo);
        }

        var inicio = hoje.AddDays(-7 * Semanas);
        var usuario = new Usuario { Nome = Nome, UserName = Email, Email = Email, CriadoEm = Instante(inicio, 9) };
        var criado = await usuarios.CreateAsync(usuario, Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)));
        if (!criado.Succeeded)
            throw new InvalidOperationException(string.Join("; ", criado.Errors.Select(e => e.Description)));

        // --- Perfil ---
        var perfil = new Perfil
        {
            UsuarioId = usuario.Id,
            DataNascimento = hoje.AddYears(-29).AddDays(-40),
            Sexo = Sexo.Feminino,
            AlturaCm = 168,
            PesoKg = 72.0m,
            PesoMetaKg = 66.0m,
            NivelAtividade = NivelAtividade.Moderado,
            Objetivo = Objetivo.Emagrecer,
            DiasAcademiaPorSemana = 4,
            SemLactose = false,
            AtualizadoEm = Instante(inicio, 9),
        };
        db.Perfis.Add(perfil);
        await db.SaveChangesAsync(ct);

        await CriarTreinosAsync(db, usuario.Id, perfil, inicio, hoje, rnd, ct);
        await CriarCheckinsAsync(db, perfil, inicio, hoje, rnd, ct);
        await CriarHabitosEDiarioAsync(db, servicos, usuario.Id, perfil, inicio, hoje, rnd, ct);
        CriarExtras(db, usuario.Id, hoje);
        await db.SaveChangesAsync(ct);

        return usuario;
    }

    private static DateTimeOffset Instante(DateOnly dia, int hora, int minuto = 0) =>
        new(dia.ToDateTime(new TimeOnly(hora, minuto)), Comum.Calendario.FusoBrasil.GetUtcOffset(dia.ToDateTime(TimeOnly.MinValue)));

    /// <summary>Treinos de segunda, terça, quinta e sexta (com algumas faltas), carga pela progressão do app.</summary>
    private static async Task CriarTreinosAsync(FolegoDbContext db, string usuarioId, Perfil perfil, DateOnly inicio, DateOnly hoje,
        Random rnd, CancellationToken ct)
    {
        var gerado = GeradorTreino.Gerar(perfil.DiasAcademiaPorSemana, perfil.Objetivo);
        var plano = new PlanoTreino
        {
            UsuarioId = usuarioId,
            Nome = gerado.Nome,
            Descricao = gerado.Descricao,
            DiasPorSemana = perfil.DiasAcademiaPorSemana,
            CriadoEm = Instante(inicio, 9),
            Fichas = gerado.Fichas.Select((f, i) => new FichaTreino
            {
                Ordem = i,
                Letra = f.Letra,
                Nome = f.Nome,
                Itens = f.Itens.Select((it, j) => new ItemFicha
                {
                    Ordem = j, ExercicioSlug = it.ExercicioSlug, Series = it.Series, RepsMin = it.RepsMin, RepsMax = it.RepsMax,
                    DescansoSeg = it.DescansoSeg,
                }).ToList(),
            }).ToList(),
        };
        db.PlanosTreino.Add(plano);
        await db.SaveChangesAsync(ct);

        var ultimas = new Dictionary<string, List<SerieFeita>>();
        var proxima = 0;
        for (var dia = inicio; dia < hoje; dia = dia.AddDays(1))
        {
            if (dia.DayOfWeek is not (DayOfWeek.Monday or DayOfWeek.Tuesday or DayOfWeek.Thursday or DayOfWeek.Friday) || rnd.NextDouble() < 0.1)
                continue;

            var ficha = plano.Fichas[proxima % plano.Fichas.Count];
            proxima++;
            var hora = 18 + rnd.Next(0, 2);
            var sessao = new SessaoTreino
            {
                UsuarioId = usuarioId,
                FichaTreinoId = ficha.Id,
                LetraFicha = ficha.Letra,
                NomeFicha = ficha.Nome,
                IniciadaEm = Instante(dia, hora, rnd.Next(0, 50)),
            };

            var minuto = 0;
            foreach (var item in ficha.Itens)
            {
                var exercicio = CatalogoExercicios.Obter(item.ExercicioSlug);
                var anterior = ultimas.GetValueOrDefault(item.ExercicioSlug, []);
                var sugestao = ProgressaoCarga.Sugerir(exercicio, item.Series, item.RepsMin, item.RepsMax, anterior);
                var carga = exercicio.UsaCarga ? sugestao.CargaKg ?? CargaInicial(exercicio) : 0;
                // Repetições: na maioria das sessões, uma a mais que da última vez; carga nova recomeça perto do mínimo.
                var base_ = anterior.Count == 0 || sugestao.Tipo is TipoSugestao.Subir or TipoSugestao.Baixar
                    ? item.RepsMin + 1
                    : Math.Min(item.RepsMax, anterior.Min(s => s.Repeticoes) + (rnd.NextDouble() < 0.75 ? 1 : 0));

                var feitas = new List<SerieFeita>();
                for (var s = 0; s < item.Series; s++)
                {
                    // Cansaço: às vezes a última série sai com uma a menos (menos quando já está no máximo da faixa).
                    var cansou = s == item.Series - 1 && base_ < item.RepsMax && rnd.NextDouble() < 0.3;
                    var reps = Math.Clamp(base_ - (cansou ? 1 : 0), 1, item.RepsMax);
                    minuto += 2;
                    sessao.Series.Add(new SerieRegistrada
                    {
                        ExercicioSlug = item.ExercicioSlug,
                        Ordem = s + 1,
                        CargaKg = carga,
                        Repeticoes = reps,
                        RegistradaEm = sessao.IniciadaEm.AddMinutes(minuto),
                    });
                    feitas.Add(new SerieFeita(carga, reps));
                }
                ultimas[item.ExercicioSlug] = feitas;
            }
            sessao.FinalizadaEm = sessao.IniciadaEm.AddMinutes(minuto + 5);
            db.SessoesTreino.Add(sessao);
        }
        await db.SaveChangesAsync(ct);
    }

    private static decimal CargaInicial(Exercicio e) => (e.Equipamento, e.Tipo, e.MusculoPrincipal) switch
    {
        (Equipamento.Halteres, TipoExercicio.Composto, _) => 10,
        (Equipamento.Halteres, _, _) => 5,
        (Equipamento.Barra, TipoExercicio.Composto, Musculo.Quadriceps or Musculo.Posteriores or Musculo.Gluteos) => 30,
        (Equipamento.Barra, TipoExercicio.Composto, _) => 20,
        (Equipamento.Barra, _, _) => 12,
        (Equipamento.Maquina, TipoExercicio.Composto, Musculo.Quadriceps or Musculo.Posteriores or Musculo.Gluteos) => 70,
        (Equipamento.Maquina, _, _) => 25,
        (Equipamento.Polia, _, _) => 15,
        (Equipamento.Kettlebell, _, _) => 12,
        _ => 0,
    };

    /// <summary>Check-in toda segunda, com o peso caindo ~0,45 kg por semana; o plano adaptativo roda a cada um.</summary>
    private static async Task CriarCheckinsAsync(FolegoDbContext db, Perfil perfil, DateOnly inicio, DateOnly hoje, Random rnd, CancellationToken ct)
    {
        var segunda = inicio.AddDays(((int)DayOfWeek.Monday - (int)inicio.DayOfWeek + 7) % 7);
        var semana = 0;
        for (var dia = segunda; dia <= hoje; dia = dia.AddDays(7), semana++)
        {
            // Começa rápido (semanas 1–3), estabiliza no meio, volta a cair depois do ajuste.
            var peso = 72.0 - semana * 0.45 - (semana is >= 1 and <= 3 ? 0.35 * semana : 1.0) + (rnd.NextDouble() - 0.5) * 0.3;
            if (semana == 0)
                peso = 72.0;
            var kg = Math.Round((decimal)peso, 1, MidpointRounding.AwayFromZero);

            db.Checkins.Add(new CheckinSemanal
            {
                UsuarioId = perfil.UsuarioId, Data = dia, PesoKg = kg, CinturaCm = Math.Round(84m - semana * 0.6m, 1),
                CriadoEm = Instante(dia, 7, 30),
            });
            await db.SaveChangesAsync(ct);

            perfil.PesoKg = kg;
            await CheckinEndpoints.AjustarAsync(db, perfil, dia, ct);
            await db.SaveChangesAsync(ct);
        }
    }

    /// <summary>Água, sono, passos e diário (a partir do cardápio sugerido, com variação), em ~85% dos dias.</summary>
    private static async Task CriarHabitosEDiarioAsync(FolegoDbContext db, IServiceProvider servicos, string usuarioId, Perfil perfil,
        DateOnly inicio, DateOnly hoje, Random rnd, CancellationToken ct)
    {
        var planos = servicos.GetRequiredService<ServicoPlano>();
        var metaKcal = planos.Calcular(perfil).Plano?.MetaKcal ?? 1800;
        var metaAgua = planos.Calcular(perfil).Plano?.AguaMl ?? 2500;

        for (var dia = inicio; dia <= hoje; dia = dia.AddDays(1))
        {
            var ehHoje = dia == hoje;
            db.RegistrosDiarios.Add(new RegistroDiario
            {
                UsuarioId = usuarioId,
                Data = dia,
                AguaMl = ehHoje ? 1000 : (int)(Math.Round(metaAgua * (0.75 + rnd.NextDouble() * 0.45) / 250) * 250),
                SonoHoras = Math.Round((decimal)(6 + rnd.NextDouble() * 2.5), 1, MidpointRounding.AwayFromZero),
                Passos = ehHoje ? null : 5000 + rnd.Next(0, 7000),
                AtualizadoEm = Instante(dia, 22),
            });

            if (!ehHoje && rnd.NextDouble() < 0.15)
                continue; // dia sem diário

            var cardapio = GeradorCardapio.Gerar(metaKcal, dia, RestricoesCardapio.Nenhuma);
            var n = 0;
            foreach (var refeicao in cardapio)
            {
                if (ehHoje && refeicao.Refeicao is not (Refeicao.CafeDaManha or Refeicao.Almoco))
                    continue;
                if (refeicao.Refeicao == Refeicao.Ceia && rnd.NextDouble() < 0.5)
                    continue;
                foreach (var item in refeicao.Itens)
                {
                    db.RegistrosAlimentos.Add(new RegistroAlimento
                    {
                        UsuarioId = usuarioId,
                        Data = dia,
                        Refeicao = refeicao.Refeicao,
                        AlimentoId = item.Alimento.Id,
                        Gramas = Math.Round(item.Gramas * (decimal)(0.9 + rnd.NextDouble() * 0.2) / 5) * 5,
                        RegistradoEm = Instante(dia, 8 + n / 3, n % 60),
                    });
                    n++;
                }
            }
        }
        await db.SaveChangesAsync(ct);
    }

    private static void CriarExtras(FolegoDbContext db, string usuarioId, DateOnly hoje)
    {
        db.RefeicoesFavoritas.Add(new RefeicaoFavorita
        {
            UsuarioId = usuarioId, Nome = "Almoço de sempre", CriadaEm = Instante(hoje.AddDays(-40), 13),
            Itens = [new() { Ordem = 0, AlimentoId = 3, Gramas = 150 }, new() { Ordem = 1, AlimentoId = 561, Gramas = 100 },
                     new() { Ordem = 2, AlimentoId = 410, Gramas = 120 }, new() { Ordem = 3, AlimentoId = 78, Gramas = 40 }],
        });
        db.RefeicoesFavoritas.Add(new RefeicaoFavorita
        {
            UsuarioId = usuarioId, Nome = "Café rápido", CriadaEm = Instante(hoje.AddDays(-35), 8),
            Itens = [new() { Ordem = 0, AlimentoId = 53, Gramas = 50 }, new() { Ordem = 1, AlimentoId = 488, Gramas = 100 },
                     new() { Ordem = 2, AlimentoId = 182, Gramas = 90 }],
        });

        db.ConfiguracoesEconomia.Add(new ConfiguracaoEconomia
        {
            UsuarioId = usuarioId, MensalidadeAcademia = 109.90m, PrecoDelivery = 42m, CustoRefeicaoCasa = 14m,
            AtualizadoEm = Instante(hoje.AddDays(-50), 20),
        });
        db.GastosSuplementos.Add(new GastoSuplemento { UsuarioId = usuarioId, Data = hoje.AddDays(-20), Descricao = "Whey protein", Valor = 129.90m });
        db.GastosSuplementos.Add(new GastoSuplemento { UsuarioId = usuarioId, Data = hoje.AddDays(-5), Descricao = "Creatina", Valor = 79.90m });

        // Dois exames: ferritina baixa melhorando, colesterol um pouco alto.
        db.Exames.Add(new Exame
        {
            UsuarioId = usuarioId, Data = hoje.AddMonths(-7), Laboratorio = "Laboratório Exemplo", CriadoEm = Instante(hoje.AddMonths(-7), 10),
            Resultados =
            [
                new() { Marcador = "hemoglobina", Valor = 11.6m, Unidade = "g/dL", ReferenciaMin = 12, ReferenciaMax = 15.5m },
                new() { Marcador = "ferritina", Valor = 9m, Unidade = "ng/mL", ReferenciaMin = 15, ReferenciaMax = 150 },
                new() { Marcador = "glicose", Valor = 88m, Unidade = "mg/dL", ReferenciaMin = 70, ReferenciaMax = 99 },
                new() { Marcador = "colesterol-total", Valor = 205m, Unidade = "mg/dL", ReferenciaMax = 190 },
            ],
        });
        db.Exames.Add(new Exame
        {
            UsuarioId = usuarioId, Data = hoje.AddDays(-20), Laboratorio = "Laboratório Exemplo", CriadoEm = Instante(hoje.AddDays(-20), 10),
            Resultados =
            [
                new() { Marcador = "hemoglobina", Valor = 12.4m, Unidade = "g/dL", ReferenciaMin = 12, ReferenciaMax = 15.5m },
                new() { Marcador = "ferritina", Valor = 13m, Unidade = "ng/mL", ReferenciaMin = 15, ReferenciaMax = 150 },
                new() { Marcador = "glicose", Valor = 86m, Unidade = "mg/dL", ReferenciaMin = 70, ReferenciaMax = 99 },
                new() { Marcador = "colesterol-total", Valor = 196m, Unidade = "mg/dL", ReferenciaMax = 190 },
                new() { Marcador = "vitamina-d", Valor = 31m, Unidade = "ng/mL", ReferenciaMin = 30, ReferenciaMax = 100 },
            ],
        });
    }
}
