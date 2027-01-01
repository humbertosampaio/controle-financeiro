using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Transferencias;

/// <summary>
/// A transação está na transferência vigente <see cref="IdTransferenciaPropria"/>, entre contas do próprio usuário, e por
/// isso não é despesa, não paga fatura nem entra em outra transferência.
/// </summary>
public sealed class ErroTransacaoEmTransferenciaPropria : Erro
{
    public IdTransferenciaPropria IdTransferenciaPropria { get; }

    internal ErroTransacaoEmTransferenciaPropria(IdTransferenciaPropria idTransferenciaPropria)
        : base(
            "Transferencias.TransacaoEmTransferenciaPropria",
            "A transação está numa transferência entre contas próprias; desfaça a transferência antes de usá-la.")
    {
        IdTransferenciaPropria = idTransferenciaPropria;
    }
}
