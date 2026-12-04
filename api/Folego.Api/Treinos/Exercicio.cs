namespace Folego.Api.Treinos;

/// <summary>Músculos usados no app (os mesmos que o corpo 3D da Fase 6 vai acender).</summary>
public enum Musculo
{
    Peitoral,
    Costas,
    Trapezio,
    Ombros,
    Biceps,
    Triceps,
    Antebracos,
    Abdomen,
    Lombar,
    Gluteos,
    Quadriceps,
    Posteriores,
    Panturrilhas,
    Adutores,
}

public enum Equipamento
{
    PesoCorporal,
    Barra,
    Halteres,
    Maquina,
    Polia,
    Kettlebell,
}

/// <summary>Composto mexe várias articulações (sobe carga de 2,5 a 5 kg); isolado, uma só.</summary>
public enum TipoExercicio
{
    Composto,
    Isolado,
}

/// <summary>Como a série é contada: repetições ou segundos (ex.: prancha).</summary>
public enum Medida
{
    Repeticoes,
    Segundos,
}

public record Exercicio(
    string Slug,
    string Nome,
    Musculo MusculoPrincipal,
    IReadOnlyList<Musculo> MusculosSecundarios,
    Equipamento Equipamento,
    TipoExercicio Tipo,
    Medida Medida,
    IReadOnlyList<string> Execucao,
    string Dica)
{
    public bool UsaCarga => Equipamento != Equipamento.PesoCorporal;
}
