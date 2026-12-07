using Ardalis.SmartEnum;

namespace ControleFinanceiro.Agente.Avaliacao;

/// <summary>O que a avaliação concluiu de uma transação listada, diante do gabarito.</summary>
public sealed class ResultadoAvaliacao : SmartEnum<ResultadoAvaliacao>
{
    /// <summary>Sugeriu a despesa do gabarito.</summary>
    public static readonly ResultadoAvaliacao Acerto = new("Acerto", 0);

    /// <summary>Sugeriu outra despesa que não a do gabarito.</summary>
    public static readonly ResultadoAvaliacao Erro = new("Erro", 1);

    /// <summary>Registrou a transação sem sugestão. Na transação sem vínculo no gabarito, é o certo.</summary>
    public static readonly ResultadoAvaliacao SemSugestao = new("SemSugestao", 2);

    /// <summary>Não registrou nada para a transação.</summary>
    public static readonly ResultadoAvaliacao NaoAvaliada = new("NaoAvaliada", 3);

    /// <summary>Sugeriu uma despesa para a transação que o gabarito deixa sem vínculo.</summary>
    public static readonly ResultadoAvaliacao SugestaoIndevida = new("SugestaoIndevida", 4);

    private ResultadoAvaliacao(string name, int value) : base(name, value)
    {
    }
}
