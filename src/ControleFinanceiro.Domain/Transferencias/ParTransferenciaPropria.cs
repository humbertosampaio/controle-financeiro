using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Transferencias;

/// <summary>
/// A saída e a entrada de uma transferência entre contas próprias: a transação que tirou o dinheiro da conta de origem e a que o
/// pôs na de destino, nunca a mesma. A ordem conta: o par invertido é outro par.
/// </summary>
public sealed class ParTransferenciaPropria : ValueObject
{
    public IdTransacao IdSaida { get; }

    public IdTransacao IdEntrada { get; }

    private ParTransferenciaPropria(IdTransacao idSaida, IdTransacao idEntrada)
    {
        IdSaida = idSaida;
        IdEntrada = idEntrada;
    }

    public static Result<ParTransferenciaPropria> Criar(IdTransacao idSaida, IdTransacao idEntrada)
    {
        return Result.SuccessIf(
            idSaida != idEntrada,
            new ParTransferenciaPropria(idSaida, idEntrada),
            "A saída e a entrada da transferência são a mesma transação.");
    }

    /// <summary>Verdadeiro quando a transação é a saída ou a entrada do par.</summary>
    public bool Contem(IdTransacao idTransacao) => IdSaida == idTransacao || IdEntrada == idTransacao;

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return IdSaida;
        yield return IdEntrada;
    }
}
