using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Transacoes;

/// <summary>
/// Identidade composta pelo identificador do banco: cada uma gerada é diferente das outras. Para uma identidade
/// composta pela data, use a do <see cref="Lancamento"/> do fixture.
/// </summary>
internal sealed class IdentidadeLancamentoCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((string identificador) => IdentidadeLancamento.Composta(identificador).Value);
    }
}
