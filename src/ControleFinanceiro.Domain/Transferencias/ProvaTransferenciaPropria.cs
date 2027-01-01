namespace ControleFinanceiro.Domain.Transferencias;

/// <summary>
/// O que as contrapartes de uma saída e de uma entrada provam sobre serem a mesma transferência: cada uma é conferida com o banco
/// da conta da outra.
/// </summary>
public sealed class ProvaTransferenciaPropria : ValueObject
{
    /// <summary>Se a contraparte da saída é o usuário na conta da entrada.</summary>
    public EvidenciaContaPropria EvidenciaSaida { get; }

    /// <summary>Se a contraparte da entrada é o usuário na conta da saída.</summary>
    public EvidenciaContaPropria EvidenciaEntrada { get; }

    /// <summary>Verdadeiro quando a saída e a entrada provam a conta uma da outra.</summary>
    public bool EhComprovada =>
        EvidenciaSaida == EvidenciaContaPropria.Comprovada && EvidenciaEntrada == EvidenciaContaPropria.Comprovada;

    /// <summary>Basta uma das contrapartes dizer que a outra conta não é aquela.</summary>
    public bool EhContraditoria =>
        EvidenciaSaida == EvidenciaContaPropria.Contraditoria || EvidenciaEntrada == EvidenciaContaPropria.Contraditoria;

    public ProvaTransferenciaPropria(EvidenciaContaPropria evidenciaSaida, EvidenciaContaPropria evidenciaEntrada)
    {
        EvidenciaSaida = evidenciaSaida;
        EvidenciaEntrada = evidenciaEntrada;
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return EvidenciaSaida;
        yield return EvidenciaEntrada;
    }
}
