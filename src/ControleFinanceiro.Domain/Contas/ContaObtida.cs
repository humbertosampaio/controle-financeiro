namespace ControleFinanceiro.Domain.Contas;

/// <summary>A conta de onde veio um extrato, como a importação a obteve.</summary>
/// <param name="Conta">A conta que o usuário já tinha, ou a criada agora.</param>
/// <param name="Criada">Se a conta foi criada agora e ainda precisa ser gravada.</param>
public sealed record class ContaObtida(ContaBancaria Conta, bool Criada);
