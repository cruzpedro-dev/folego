using Folego.Api.Data;

namespace Folego.Api.Habitos;

/// <summary>Hábitos de um dia: água, sono e passos (informados à mão por enquanto).</summary>
public class RegistroDiario
{
    public int Id { get; set; }

    public required string UsuarioId { get; set; }

    public Usuario? Usuario { get; set; }

    /// <summary>Dia no horário de Brasília.</summary>
    public DateOnly Data { get; set; }

    public int AguaMl { get; set; }

    /// <summary>Horas dormidas na noite que terminou neste dia.</summary>
    public decimal? SonoHoras { get; set; }

    public int? Passos { get; set; }

    public DateTimeOffset AtualizadoEm { get; set; }
}
