namespace ControleFinanceiro.Worker;

/// <summary>A seção <c>ProcessamentoOutbox</c> da configuração.</summary>
public sealed record ProcessamentoOutboxOptions
{
    public const string Secao = "ProcessamentoOutbox";

    /// <summary>A espera entre uma volta e a seguinte. Cada volta trata as pendentes até não haver mais ou até uma falhar.</summary>
    public TimeSpan Intervalo { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Quantas falhas uma mensagem aceita antes de deixar de ser tentada.</summary>
    public int FalhasMaximas { get; init; } = 10;
}
