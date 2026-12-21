using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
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

    [Theory, DomainAutoData]
    public void ObterPeriodoReleitura_Quando_FimAteHoje_Deve_ComecarSeteDiasAntesDoFimETerminarHoje(
        ImportacaoExtrato sut,
        byte diasDepoisFim)
    {
        DateOnly hoje = sut.Periodo.Fim.AddDays(diasDepoisFim);

        Periodo result = sut.ObterPeriodoReleitura(hoje);

        result.Should().Be(Periodo.Criar(sut.Periodo.Fim.AddDays(-7), hoje).Value);
    }

    [Theory]
    [InlineDomainAutoData(1)]
    [InlineDomainAutoData(7)]
    public void ObterPeriodoReleitura_Quando_FimDepoisDeHojeAteSeteDias_Deve_ComecarSeteDiasAntesDoFim(
        int diasFimDepoisHoje,
        ImportacaoExtrato sut)
    {
        DateOnly hoje = sut.Periodo.Fim.AddDays(-diasFimDepoisHoje);

        Periodo result = sut.ObterPeriodoReleitura(hoje);

        result.Should().Be(Periodo.Criar(sut.Periodo.Fim.AddDays(-7), hoje).Value);
    }

    [Theory]
    [InlineDomainAutoData(8)]
    [InlineDomainAutoData(30)]
    public void ObterPeriodoReleitura_Quando_FimMaisDeSeteDiasDepoisDeHoje_Deve_ComecarETerminarHoje(
        int diasFimDepoisHoje,
        ImportacaoExtrato sut)
    {
        DateOnly hoje = sut.Periodo.Fim.AddDays(-diasFimDepoisHoje);

        Periodo result = sut.ObterPeriodoReleitura(hoje);

        result.Should().Be(Periodo.Criar(hoje, hoje).Value);
    }

    private static ImportacaoExtrato Com(Fixture fixture, ContaBancaria conta, Periodo periodo)
    {
        fixture.Inject(conta);
        fixture.Inject(periodo);
        return fixture.Create<ImportacaoExtrato>();
    }
}
