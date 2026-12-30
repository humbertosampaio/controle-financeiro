using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Beneficiarios;

/// <summary>Um beneficiário novo, com o <see cref="Alias"/> quando ele vem de uma transação importada.</summary>
public sealed class BeneficiarioNovo : IItemLoteBeneficiarios
{
    public TextoObrigatorio Nome { get; }

    /// <summary>Nulo no cadastro manual, sem transação.</summary>
    public Alias? Alias { get; }

    public BeneficiarioNovo(TextoObrigatorio nome, Alias? alias)
    {
        Nome = nome;
        Alias = alias;
    }
}
