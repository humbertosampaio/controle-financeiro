using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Empresas;

/// <summary>
/// A transação é um aporte na empresa <see cref="IdEmpresa"/>, do próprio usuário, e por isso não é despesa nem paga fatura.
/// </summary>
public sealed class ErroTransacaoEhAporte : Erro
{
    public IdEmpresa IdEmpresa { get; }

    /// <summary>Fica fora da descrição, que é fixa.</summary>
    public TextoObrigatorio RazaoSocial { get; }

    internal ErroTransacaoEhAporte(IdEmpresa idEmpresa, TextoObrigatorio razaoSocial)
        : base(
            "Empresas.TransacaoEhAporte",
            "A transação é um aporte numa empresa do usuário, que não é despesa nem pagamento de fatura.")
    {
        IdEmpresa = idEmpresa;
        RazaoSocial = razaoSocial;
    }
}
