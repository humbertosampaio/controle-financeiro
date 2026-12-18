using Ardalis.SmartEnum;

namespace ControleFinanceiro.Application.OpenFinance;

/// <summary>
/// O motivo fixo por que a <see cref="IFonteOpenFinance"/> não leu. É o que a saída para o modelo usa, no lugar da
/// mensagem.
/// </summary>
public sealed class TipoFalhaOpenFinance : SmartEnum<TipoFalhaOpenFinance>
{
    /// <summary>A configuração do provedor não existe ou está incompleta neste host.</summary>
    public static readonly TipoFalhaOpenFinance NaoConfigurado = new(nameof(NaoConfigurado), 0);

    /// <summary>O provedor recusou as credenciais.</summary>
    public static readonly TipoFalhaOpenFinance Autenticacao = new(nameof(Autenticacao), 1);

    /// <summary>Uma conexão configurada não existe mais no provedor: o usuário renovou ou revogou a autorização.</summary>
    public static readonly TipoFalhaOpenFinance ConexaoExpirada = new(nameof(ConexaoExpirada), 2);

    /// <summary>O provedor está fora do ar, demorou demais ou recusou o pedido por excesso de chamadas.</summary>
    public static readonly TipoFalhaOpenFinance Indisponivel = new(nameof(Indisponivel), 3);

    /// <summary>O provedor respondeu algo que a leitura não entende, ou um dado fora das regras da importação.</summary>
    public static readonly TipoFalhaOpenFinance RespostaInvalida = new(nameof(RespostaInvalida), 4);

    private TipoFalhaOpenFinance(string name, int value) : base(name, value)
    {
    }
}
