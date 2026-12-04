using Folego.Api.Data;

namespace Folego.Api.Nutricao;

public enum Refeicao
{
    CafeDaManha,
    Almoco,
    Lanche,
    Jantar,
    Ceia,
}

/// <summary>Um alimento comido: qual (id da TACO), quanto (gramas), em que refeição e dia.</summary>
public class RegistroAlimento
{
    public int Id { get; set; }

    public required string UsuarioId { get; set; }

    public Usuario? Usuario { get; set; }

    /// <summary>Dia no horário de Brasília.</summary>
    public DateOnly Data { get; set; }

    public Refeicao Refeicao { get; set; }

    public int AlimentoId { get; set; }

    public decimal Gramas { get; set; }

    public DateTimeOffset RegistradoEm { get; set; }
}

/// <summary>Refeição salva para registrar de novo com um toque (o "almoço de sempre").</summary>
public class RefeicaoFavorita
{
    public int Id { get; set; }

    public required string UsuarioId { get; set; }

    public Usuario? Usuario { get; set; }

    public required string Nome { get; set; }

    public DateTimeOffset CriadaEm { get; set; }

    public List<ItemFavorita> Itens { get; set; } = [];
}

public class ItemFavorita
{
    public int Id { get; set; }

    public int RefeicaoFavoritaId { get; set; }

    public RefeicaoFavorita? RefeicaoFavorita { get; set; }

    public int Ordem { get; set; }

    public int AlimentoId { get; set; }

    public decimal Gramas { get; set; }
}
