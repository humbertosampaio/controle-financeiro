using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Importacoes;

public sealed class ImportacaoExtratoTests
{
    [Theory, DomainAutoData]
    public void PeriodoNaoImportado_Quando_PrimeiraImportacao_Deve_RetornarNada(ImportacaoExtrato sut)
    {
        Maybe<Periodo> result = sut.PeriodoNaoImportado(Maybe.None);

        result.Should().HaveNoValue();
    }

    [Theory]
    [InlineDomainAutoData(1)]
    [InlineDomainAutoData(0)]
    [InlineDomainAutoData(-5)]
    public void PeriodoNaoImportado_Quando_PeriodoContiguoOuSobreposto_Deve_RetornarNada(
        int diasDoFimAnteriorAoInicio,
        ContaBancaria conta,
        Periodo periodoAnterior,
        Fixture fixture)
    {
        ImportacaoExtrato ultima = Com(fixture, conta, periodoAnterior);
        DateOnly inicio = ultima.Periodo.Fim.AddDays(diasDoFimAnteriorAoInicio);
        ImportacaoExtrato sut = Com(fixture, conta, Periodo.Criar(inicio, inicio.AddDays(30)).Value);

        Maybe<Periodo> result = sut.PeriodoNaoImportado(ultima);

        result.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void PeriodoNaoImportado_Quando_DiasEntreAsImportacoes_Deve_RetornarOsDiasFaltantes(
        ContaBancaria conta,
        Periodo periodoAnterior,
        Fixture fixture)
    {
        ImportacaoExtrato ultima = Com(fixture, conta, periodoAnterior);
        DateOnly inicio = ultima.Periodo.Fim.AddDays(4);
        ImportacaoExtrato sut = Com(fixture, conta, Periodo.Criar(inicio, inicio.AddDays(30)).Value);

        Maybe<Periodo> result = sut.PeriodoNaoImportado(ultima);

        result.Should().HaveValue(Periodo.Criar(ultima.Periodo.Fim.AddDays(1), ultima.Periodo.Fim.AddDays(3)).Value);
    }

    [Theory, DomainAutoData]
    public void PeriodoNaoImportado_Quando_UltimaDeOutraConta_Deve_LancarExcecao(
        ImportacaoExtrato sut,
        ImportacaoExtrato importacaoOutraConta)
    {
        Action conferir = () => sut.PeriodoNaoImportado(importacaoOutraConta);

        conferir.Should().ThrowExactly<ArgumentException>().WithParameterName("ultima");
    }

    [Theory]
    [InlineDomainAutoData("open-finance-conta")]
    [InlineDomainAutoData("open-finance-cartao")]
    public void EhOpenFinance_Quando_FonteOpenFinance_Deve_SerVerdadeiro(string codigoFonte, Fixture fixture)
    {
        fixture.Inject(FonteImportacao.FromValue(codigoFonte));

        ImportacaoExtrato sut = fixture.Create<ImportacaoExtrato>();

        sut.EhOpenFinance.Should().BeTrue();
    }

    [Theory]
    [InlineDomainAutoData("c6-conta-csv")]
    [InlineDomainAutoData("mercado-pago-conta-csv")]
    [InlineDomainAutoData("c6-cartao-csv")]
    [InlineDomainAutoData("mercado-pago-cartao-csv")]
    public void EhOpenFinance_Quando_FonteArquivo_Deve_SerFalso(string codigoFonte, Fixture fixture)
    {
        fixture.Inject(FonteImportacao.FromValue(codigoFonte));

        ImportacaoExtrato sut = fixture.Create<ImportacaoExtrato>();

        sut.EhOpenFinance.Should().BeFalse();
    }

    private static ImportacaoExtrato Com(Fixture fixture, ContaBancaria conta, Periodo periodo)
    {
        fixture.Inject(conta);
        fixture.Inject(periodo);
        return fixture.Create<ImportacaoExtrato>();
    }
}
