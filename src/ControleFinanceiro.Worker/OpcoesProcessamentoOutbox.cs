namespace ControleFinanceiro.Worker;

/// <summary>A seção <c>ProcessamentoOutbox</c> da configuração.</summary>
public sealed class OpcoesProcessamentoOutbox
{
    public const string Secao = "ProcessamentoOutbox";

    /// <summary>A espera entre uma volta e a seguinte. Cada volta trata as pendentes até não haver mais ou até uma falhar.</summary>
    public TimeSpan Intervalo { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Quantas falhas uma mensagem aceita antes de deixar de ser tentada.</summary>
    public int TentativasMaximas { get; set; } = 10;
}
