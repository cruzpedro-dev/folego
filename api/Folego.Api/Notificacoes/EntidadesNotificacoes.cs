using Folego.Api.Data;

namespace Folego.Api.Notificacoes;

/// <summary>Um aparelho/navegador que aceitou receber notificações (o que o PushManager.subscribe devolve).</summary>
public class InscricaoPush
{
    public int Id { get; set; }

    public required string UsuarioId { get; set; }

    public Usuario? Usuario { get; set; }

    /// <summary>Endereço no serviço de push (Google, Mozilla, Apple, Microsoft). Identifica o aparelho.</summary>
    public required string Endpoint { get; set; }

    /// <summary>Chave pública do navegador (base64url).</summary>
    public required string P256dh { get; set; }

    /// <summary>Segredo de autenticação do navegador (base64url).</summary>
    public required string Auth { get; set; }

    public DateTimeOffset CriadaEm { get; set; }

    public DateTimeOffset? UltimoEnvioEm { get; set; }

    /// <summary>Erros seguidos (fora 404/410, que apagam na hora). Passou do limite, a inscrição sai.</summary>
    public int FalhasSeguidas { get; set; }
}

/// <summary>Quais lembretes a pessoa quer e em que horário (horário de Brasília).</summary>
public class PreferenciasLembretes
{
    public required string UsuarioId { get; set; }

    public Usuario? Usuario { get; set; }

    public bool Agua { get; set; } = true;

    public TimeOnly AguaInicio { get; set; } = new(9, 0);

    public TimeOnly AguaFim { get; set; } = new(21, 0);

    /// <summary>De quantas em quantas horas conferir a água (1 a 4).</summary>
    public int AguaIntervaloHoras { get; set; } = 2;

    public bool Treino { get; set; } = true;

    public TimeOnly TreinoHorario { get; set; } = new(18, 0);

    public bool Checkin { get; set; } = true;

    public DayOfWeek CheckinDia { get; set; } = DayOfWeek.Sunday;

    public TimeOnly CheckinHorario { get; set; } = new(10, 0);

    public DateTimeOffset AtualizadoEm { get; set; }
}

public enum TipoLembrete
{
    Agua,
    Treino,
    Checkin,
}

/// <summary>
/// Lembrete já mandado. A chave única (pessoa, tipo, dia, janela) impede repetir, mesmo se dois disparos
/// rodarem juntos: quem grava primeiro envia, o outro desiste.
/// </summary>
public class LembreteEnviado
{
    public long Id { get; set; }

    public required string UsuarioId { get; set; }

    public Usuario? Usuario { get; set; }

    public TipoLembrete Tipo { get; set; }

    public DateOnly Data { get; set; }

    /// <summary>Qual conferência do dia (a água tem várias; treino e check-in, só a 0).</summary>
    public int Janela { get; set; }

    public DateTimeOffset EnviadoEm { get; set; }
}
