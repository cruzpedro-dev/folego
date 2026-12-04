namespace Folego.Api.Treinos;

// --- Exercícios ---

public record ExercicioResumo(
    string Slug,
    string Nome,
    Musculo Musculo,
    string MusculoNome,
    Equipamento Equipamento,
    string EquipamentoNome,
    Medida Medida,
    bool UsaCarga)
{
    public static ExercicioResumo De(Exercicio e) => new(
        e.Slug, e.Nome, e.MusculoPrincipal, CatalogoExercicios.NomeMusculo(e.MusculoPrincipal),
        e.Equipamento, CatalogoExercicios.NomeEquipamento(e.Equipamento), e.Medida, e.UsaCarga);
}

public record ExercicioDetalhe(
    string Slug,
    string Nome,
    Musculo Musculo,
    string MusculoNome,
    IReadOnlyList<string> MusculosSecundarios,
    Equipamento Equipamento,
    string EquipamentoNome,
    TipoExercicio Tipo,
    Medida Medida,
    bool UsaCarga,
    IReadOnlyList<string> Execucao,
    string Dica)
{
    public static ExercicioDetalhe De(Exercicio e) => new(
        e.Slug, e.Nome, e.MusculoPrincipal, CatalogoExercicios.NomeMusculo(e.MusculoPrincipal),
        e.MusculosSecundarios.Select(CatalogoExercicios.NomeMusculo).ToList(),
        e.Equipamento, CatalogoExercicios.NomeEquipamento(e.Equipamento), e.Tipo, e.Medida, e.UsaCarga,
        e.Execucao, e.Dica);
}

public record PontoProgresso(int SessaoId, DateTimeOffset Data, decimal CargaMaxKg, int RepsNaCargaMax, decimal VolumeKg, int Series);

// --- Plano de treino ---

public record ItemFichaResposta(int Id, int Ordem, ExercicioResumo Exercicio, int Series, int RepsMin, int RepsMax, int DescansoSeg);

public record FichaResposta(int Id, string Letra, string Nome, IReadOnlyList<ItemFichaResposta> Itens);

public record SemanaResposta(int TreinosFeitos, int Meta);

public record PlanoTreinoResposta(
    int Id,
    string Nome,
    string Descricao,
    int DiasPorSemana,
    DateTimeOffset CriadoEm,
    int? ProximaFichaId,
    int? SessaoEmAndamentoId,
    SemanaResposta Semana,
    IReadOnlyList<FichaResposta> Fichas);

public record GerarTreinoRequest(int? DiasPorSemana);

public record AtualizarItemRequest(string ExercicioSlug, int Series, int RepsMin, int RepsMax, int DescansoSeg);

// --- Sessões ---

public record IniciarSessaoRequest(int FichaId);

public record RegistrarSerieRequest(string ExercicioSlug, decimal CargaKg, int Repeticoes);

public record SerieResposta(int Id, string ExercicioSlug, int Ordem, decimal CargaKg, int Repeticoes, DateTimeOffset RegistradaEm);

public record ExercicioSessao(
    ExercicioResumo Exercicio,
    int? ItemId,
    int Series,
    int RepsMin,
    int RepsMax,
    int DescansoSeg,
    SugestaoCarga Sugestao,
    DateTimeOffset? UltimaVezEm,
    IReadOnlyList<SerieFeita> UltimaVez,
    IReadOnlyList<SerieResposta> Feitas);

public record SessaoResposta(
    int Id,
    int? FichaId,
    string Letra,
    string NomeFicha,
    DateTimeOffset IniciadaEm,
    DateTimeOffset? FinalizadaEm,
    IReadOnlyList<ExercicioSessao> Exercicios);

public record SessaoResumo(
    int Id,
    string Letra,
    string NomeFicha,
    DateTimeOffset IniciadaEm,
    DateTimeOffset? FinalizadaEm,
    int Series,
    int Exercicios,
    decimal VolumeKg);
