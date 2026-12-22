using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Shared.ValueObjects;

public sealed class PeriodoTests
{
    [Theory]
    [InlineDomainAutoData(0)]
    [InlineDomainAutoData(30)]
    public void Criar_Quando_FimNoInicioOuDepois_Deve_RetornarSucesso(int diasAlemDoInicio, DateOnly inicio)
    {
        DateOnly fim = inicio.AddDays(diasAlemDoInicio);

        Result<Periodo> result = Periodo.Criar(inicio, fim);

        Periodo periodo = result.Should().Succeed().Subject;
        periodo.Inicio.Should().Be(inicio);
        periodo.Fim.Should().Be(fim);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_FimAntesDoInicio_Deve_RetornarFalha(DateOnly inicio)
    {
        Result<Periodo> result = Periodo.Criar(inicio, inicio.AddDays(-1));

        result.Should().FailWith("O início do período não pode ser depois do fim.");
    }

    [Theory, DomainAutoData]
    public void Contem_Quando_DataNasBordas_Deve_RetornarTrue(Periodo sut)
    {
        sut.Contem(sut.Inicio).Should().BeTrue();
        sut.Contem(sut.Fim).Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void Contem_Quando_DataForaDoPeriodo_Deve_RetornarFalse(Periodo sut)
    {
        sut.Contem(sut.Inicio.AddDays(-1)).Should().BeFalse();
        sut.Contem(sut.Fim.AddDays(1)).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void Contem_Quando_OutroPeriodoDentroOuNasBordas_Deve_RetornarTrue(Periodo sut)
    {
        sut.Contem(sut).Should().BeTrue();
        sut.Contem(Periodo.Criar(sut.Fim, sut.Fim).Value).Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void Contem_Quando_OutroPeriodoPassaDeUmaPonta_Deve_RetornarFalse(Periodo sut)
    {
        sut.Contem(Periodo.Criar(sut.Inicio.AddDays(-1), sut.Fim).Value).Should().BeFalse();
        sut.Contem(Periodo.Criar(sut.Inicio, sut.Fim.AddDays(1)).Value).Should().BeFalse();
    }

    // As datas são o assunto: 5 dias antes de 10/03 e 3 depois de 20/03.
    [Fact]
    public void Ampliado_Deve_ComecarAntesETerminarDepois()
    {
        Periodo sut = Periodo.Criar(new DateOnly(2026, 3, 10), new DateOnly(2026, 3, 20)).Value;

        Periodo result = sut.Ampliado(diasAntes: 5, diasDepois: 3);

        result.Should().Be(Periodo.Criar(new DateOnly(2026, 3, 5), new DateOnly(2026, 3, 23)).Value);
    }

    [Theory, DomainAutoData]
    public void Ampliado_Quando_DiasAntesNegativo_Deve_LancarExcecao(Periodo sut)
    {
        Action act = () => sut.Ampliado(diasAntes: -1, diasDepois: 0);

        act.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("diasAntes");
    }

    [Theory, DomainAutoData]
    public void Ampliado_Quando_DiasDepoisNegativo_Deve_LancarExcecao(Periodo sut)
    {
        Action act = () => sut.Ampliado(diasAntes: 0, diasDepois: -1);

        act.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("diasDepois");
    }

    [Fact]
    public void Unir_Quando_PeriodosSeparados_Deve_IrDoInicioMaisCedoAoFimMaisTarde()
    {
        Periodo sut = Periodo.Criar(new DateOnly(2026, 3, 20), new DateOnly(2026, 3, 25)).Value;
        Periodo outro = Periodo.Criar(new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 8)).Value;

        Periodo result = sut.Unir(outro);

        result.Should().Be(Periodo.Criar(new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 25)).Value);
    }

    [Fact]
    public void Unir_Quando_UmContemOOutro_Deve_SerOMaior()
    {
        Periodo maior = Periodo.Criar(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31)).Value;
        Periodo menor = Periodo.Criar(new DateOnly(2026, 3, 10), new DateOnly(2026, 3, 12)).Value;

        Periodo result = menor.Unir(maior);

        result.Should().Be(maior);
    }
}
