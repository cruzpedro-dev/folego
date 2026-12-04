using Folego.Api.Data;

namespace Folego.Api.Engajamento;

/// <summary>Duas pessoas que aceitaram fazer desafios juntas. Cada pessoa está em no máximo uma dupla.</summary>
public class Parceria
{
    public int Id { get; set; }

    public required string UsuarioAId { get; set; }

    public Usuario? UsuarioA { get; set; }

    public required string UsuarioBId { get; set; }

    public Usuario? UsuarioB { get; set; }

    public DateTimeOffset CriadaEm { get; set; }

    public List<Desafio> Desafios { get; set; } = [];

    public string Parceiro(string usuarioId) => usuarioId == UsuarioAId ? UsuarioBId : UsuarioAId;
}

/// <summary>Convite para formar dupla: código curto de uso único que vale 7 dias.</summary>
public class ConviteParceria
{
    public int Id { get; set; }

    public required string UsuarioId { get; set; }

    public Usuario? Usuario { get; set; }

    public required string Codigo { get; set; }

    public DateTimeOffset ExpiraEm { get; set; }
}

public enum TipoDesafio
{
    /// <summary>Dias na meta de água.</summary>
    Agua,

    /// <summary>Treinos terminados.</summary>
    Treinos,

    /// <summary>Soma de passos.</summary>
    Passos,

    /// <summary>Dias com o diário de refeições preenchido.</summary>
    Diario,
}

public enum ModoDesafio
{
    /// <summary>Quem fizer mais ganha.</summary>
    Competicao,

    /// <summary>Os dois somam para bater uma meta juntos.</summary>
    Cooperacao,
}

public class Desafio
{
    public int Id { get; set; }

    public int ParceriaId { get; set; }

    public Parceria? Parceria { get; set; }

    public TipoDesafio Tipo { get; set; }

    public ModoDesafio Modo { get; set; }

    /// <summary>Meta somada (só na cooperação).</summary>
    public int? Alvo { get; set; }

    public DateOnly Inicio { get; set; }

    public DateOnly Fim { get; set; }

    public required string CriadoPorId { get; set; }

    public DateTimeOffset CriadoEm { get; set; }
}
