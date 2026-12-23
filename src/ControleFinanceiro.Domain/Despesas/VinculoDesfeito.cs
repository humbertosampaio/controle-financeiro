using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// A transação cujo vínculo com a despesa que a guarda foi desfeito: nada refaz esse vínculo sozinho, só o usuário, à mão.
/// </summary>
public sealed class VinculoDesfeito : SimpleValueObject<IdTransacao>
{
    private VinculoDesfeito(IdTransacao value) : base(value)
    {
    }

    public static explicit operator VinculoDesfeito(IdTransacao idTransacao) => new(idTransacao);
}
