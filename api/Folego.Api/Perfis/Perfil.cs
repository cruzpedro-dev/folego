using Folego.Api.Data;

namespace Folego.Api.Perfis;

/// <summary>Sexo usado só na fórmula do gasto calórico (Mifflin-St Jeor).</summary>
public enum Sexo
{
    Masculino,
    Feminino,
}

public enum NivelAtividade
{
    /// <summary>Pouco ou nenhum exercício.</summary>
    Sedentario,

    /// <summary>Exercício leve 1 a 3 dias por semana.</summary>
    Leve,

    /// <summary>Exercício moderado 3 a 5 dias por semana.</summary>
    Moderado,

    /// <summary>Exercício pesado 6 a 7 dias por semana.</summary>
    Intenso,

    /// <summary>Exercício pesado todo dia ou trabalho físico.</summary>
    MuitoIntenso,
}

public enum Objetivo
{
    Emagrecer,
    Manter,
    GanharMassa,
    Saude,
}

/// <summary>Perfil e metas de uma pessoa (um por usuário).</summary>
public class Perfil
{
    public required string UsuarioId { get; set; }

    public Usuario? Usuario { get; set; }

    public DateOnly DataNascimento { get; set; }

    public Sexo Sexo { get; set; }

    public int AlturaCm { get; set; }

    public decimal PesoKg { get; set; }

    public decimal? PesoMetaKg { get; set; }

    public NivelAtividade NivelAtividade { get; set; }

    public Objetivo Objetivo { get; set; }

    public int DiasAcademiaPorSemana { get; set; }

    // Restrições alimentares (usadas na nutrição, Fase 3).
    public bool Vegetariano { get; set; }

    public bool Vegano { get; set; }

    public bool SemLactose { get; set; }

    public bool SemGluten { get; set; }

    public string? Alergias { get; set; }

    // Situações em que o app não monta plano e orienta procurar um profissional (seção 4 do planejamento).
    public bool GestanteOuAmamentando { get; set; }

    public bool CondicaoSaudeDieta { get; set; }

    public bool HistoricoTranstornoAlimentar { get; set; }

    /// <summary>Ajuste acumulado da meta de calorias pelo plano adaptativo (−500 a +500).</summary>
    public int AjusteKcal { get; set; }

    public DateTimeOffset AtualizadoEm { get; set; }
}

/// <summary>Check-in semanal: peso (e cintura, opcional) num dia.</summary>
public class CheckinSemanal
{
    public int Id { get; set; }

    public required string UsuarioId { get; set; }

    public Usuario? Usuario { get; set; }

    public DateOnly Data { get; set; }

    public decimal PesoKg { get; set; }

    public decimal? CinturaCm { get; set; }

    public string? Observacao { get; set; }

    public DateTimeOffset CriadoEm { get; set; }
}

/// <summary>Histórico dos ajustes automáticos da meta (para mostrar o porquê de cada mudança).</summary>
public class AjustePlano
{
    public int Id { get; set; }

    public required string UsuarioId { get; set; }

    public Usuario? Usuario { get; set; }

    public DateOnly Data { get; set; }

    public int DeltaKcal { get; set; }

    public int AjusteTotalKcal { get; set; }

    public required string Motivo { get; set; }
}
