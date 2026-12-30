using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

namespace ControleFinanceiro.Domain.Tests.Despesas;

public sealed class IdDespesaTests
{
    // A variante do Guid ocupa só os dois bits altos dos quatro que a propriedade Variant lê.
    private const int MenorVariante = 0x8;
    private const int MaiorVariante = 0xB;

    /// <summary>O valor foi calculado fora do código: se mudar, o id das despesas já gravadas deixa de bater com o da prevista.</summary>
    [Fact]
    public void DaRecorrente_Quando_ParConhecido_Deve_RetornarIdFixo()
    {
        IdDespesaRecorrente idRecorrente = IdDespesaRecorrente.From(Guid.Parse("0198c0de-1234-7abc-8def-0123456789ab"));

        IdDespesa id = IdDespesa.DaRecorrente(idRecorrente, (MesReferencia)(3, 2026));

        id.Value.Should().Be(Guid.Parse("019ca6b1-dc00-7447-879f-d730b496eaf1"));
    }

    [Theory, DomainAutoData]
    public void DaRecorrente_Quando_MesmoPar_Deve_RetornarOMesmoId(IdDespesaRecorrente idRecorrente, MesReferencia mes)
    {
        IdDespesa.DaRecorrente(idRecorrente, mes).Should().Be(IdDespesa.DaRecorrente(idRecorrente, mes));
    }

    [Theory, DomainAutoData]
    public void DaRecorrente_Quando_OutroMes_Deve_RetornarOutroId(IdDespesaRecorrente idRecorrente, MesReferencia mes, MesReferencia outroMes)
    {
        IdDespesa.DaRecorrente(idRecorrente, mes).Should().NotBe(IdDespesa.DaRecorrente(idRecorrente, outroMes));
    }

    [Theory, DomainAutoData]
    public void DaRecorrente_Quando_OutraRecorrente_Deve_RetornarOutroId(
        IdDespesaRecorrente idRecorrente,
        IdDespesaRecorrente idOutraRecorrente,
        MesReferencia mes)
    {
        IdDespesa.DaRecorrente(idRecorrente, mes).Should().NotBe(IdDespesa.DaRecorrente(idOutraRecorrente, mes));
    }

    [Theory]
    [InlineDomainAutoData(1, 1970)]
    [InlineDomainAutoData(12, 9999)]
    public void DaRecorrente_Quando_MesNaPontaDaFaixa_Deve_RetornarIdVersao7(int mes, int ano, IdDespesaRecorrente idRecorrente)
    {
        IdDespesa id = IdDespesa.DaRecorrente(idRecorrente, (MesReferencia)(mes, ano));

        id.Value.Version.Should().Be(7);
        id.Value.Variant.Should().BeInRange(MenorVariante, MaiorVariante);
    }

    [Theory, DomainAutoData]
    public void DaRecorrente_Quando_MesAnteriorA1970_Deve_LancarExcecao(IdDespesaRecorrente idRecorrente)
    {
        Action act = () => IdDespesa.DaRecorrente(idRecorrente, (MesReferencia)(12, 1969));

        act.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }
}
