using ControleFinanceiro.Application.OpenFinance;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

/// <summary>A recusa nasce de uma <see cref="FalhaOpenFinance"/>, com um código real, que a máscara de documentos não altera.</summary>
internal sealed class RecusaOrigemDtoCustomization : ICustomization
{
    public void Customize(IFixture fixture) => fixture.Register((FalhaOpenFinance falha) => RecusaOrigemDto.De(falha));
}
