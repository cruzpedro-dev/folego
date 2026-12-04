using Folego.Api.Data;

namespace Folego.Api.Treinos;

/// <summary>O treino atual da pessoa (um por usuário). Gerar de novo substitui o anterior.</summary>
public class PlanoTreino
{
    public int Id { get; set; }

    public required string UsuarioId { get; set; }

    public Usuario? Usuario { get; set; }

    public required string Nome { get; set; }

    public required string Descricao { get; set; }

    public int DiasPorSemana { get; set; }

    public DateTimeOffset CriadoEm { get; set; }

    public List<FichaTreino> Fichas { get; set; } = [];
}

/// <summary>Uma ficha (A, B, C…) do treino.</summary>
public class FichaTreino
{
    public int Id { get; set; }

    public int PlanoTreinoId { get; set; }

    public PlanoTreino? PlanoTreino { get; set; }

    public int Ordem { get; set; }

    public required string Letra { get; set; }

    public required string Nome { get; set; }

    public List<ItemFicha> Itens { get; set; } = [];
}

/// <summary>Um exercício da ficha, com séries, faixa de repetições (ou segundos) e descanso.</summary>
public class ItemFicha
{
    public int Id { get; set; }

    public int FichaTreinoId { get; set; }

    public FichaTreino? FichaTreino { get; set; }

    public int Ordem { get; set; }

    public required string ExercicioSlug { get; set; }

    public int Series { get; set; }

    public int RepsMin { get; set; }

    public int RepsMax { get; set; }

    public int DescansoSeg { get; set; }
}

/// <summary>Um dia de treino feito (ou em andamento, enquanto <see cref="FinalizadaEm"/> for nulo).</summary>
public class SessaoTreino
{
    public int Id { get; set; }

    public required string UsuarioId { get; set; }

    public Usuario? Usuario { get; set; }

    /// <summary>Fica nulo se o treino for gerado de novo depois; o nome e a letra ficam guardados abaixo.</summary>
    public int? FichaTreinoId { get; set; }

    public FichaTreino? FichaTreino { get; set; }

    public required string LetraFicha { get; set; }

    public required string NomeFicha { get; set; }

    public DateTimeOffset IniciadaEm { get; set; }

    public DateTimeOffset? FinalizadaEm { get; set; }

    public List<SerieRegistrada> Series { get; set; } = [];
}

/// <summary>Uma série feita: carga e repetições (ou segundos, nos exercícios por tempo).</summary>
public class SerieRegistrada
{
    public int Id { get; set; }

    public int SessaoTreinoId { get; set; }

    public SessaoTreino? SessaoTreino { get; set; }

    public required string ExercicioSlug { get; set; }

    public int Ordem { get; set; }

    public decimal CargaKg { get; set; }

    public int Repeticoes { get; set; }

    public DateTimeOffset RegistradaEm { get; set; }
}
