namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>A resposta inteira de uma ferramenta que pode falhar: traz os dados ou só o erro.</summary>
public interface IEnvelopeParaModelo : ISaidaModelo
{
    /// <summary>A falha prevista, ou nulo quando a resposta traz os dados.</summary>
    ErroParaModelo? Erro { get; }
}
