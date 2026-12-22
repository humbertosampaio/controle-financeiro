using ControleFinanceiro.Application.IA.Escritas;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;
using System.Globalization;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

public sealed class PeriodoSincronizacaoInformadoTests
{
    [Fact]
    public void Ler_Quando_InicioEFimVazios_Deve_PedirOPeriodoPadrao()
    {
        Result<Maybe<Periodo>, ErroParaModelo> resultado = PeriodoSincronizacaoInformado.Ler(inicio: "", fim: "");

        resultado.Should().Succeed().Which.HasNoValue.Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void Ler_Quando_InicioEFimValidos_Deve_RetornarOPeriodo(Periodo periodo)
    {
        Result<Maybe<Periodo>, ErroParaModelo> resultado = PeriodoSincronizacaoInformado.Ler(Texto(periodo.Inicio), Texto(periodo.Fim));

        resultado.Should().Succeed().Which.Value.Should().Be(periodo);
    }

    [Theory, DomainAutoData]
    public void Ler_Quando_InicioIgualAoFim_Deve_RetornarOPeriodoDeUmDia(DateOnly dia)
    {
        Result<Maybe<Periodo>, ErroParaModelo> resultado = PeriodoSincronizacaoInformado.Ler(Texto(dia), Texto(dia));

        resultado.Should().Succeed().Which.Value.Should().Be(Periodo.Criar(dia, dia).Value);
    }

    [Theory, DomainAutoData]
    public void Ler_Quando_ApenasOInicio_Deve_RecusarComPeriodoIncompleto(DateOnly inicio)
    {
        Result<Maybe<Periodo>, ErroParaModelo> resultado = PeriodoSincronizacaoInformado.Ler(Texto(inicio), fim: "");

        resultado.Should().FailWith(ErrosParaModelo.Sincronizacao.PeriodoIncompleto);
    }

    [Theory, DomainAutoData]
    public void Ler_Quando_ApenasOFim_Deve_RecusarComPeriodoIncompleto(DateOnly fim)
    {
        Result<Maybe<Periodo>, ErroParaModelo> resultado = PeriodoSincronizacaoInformado.Ler(inicio: "", Texto(fim));

        resultado.Should().FailWith(ErrosParaModelo.Sincronizacao.PeriodoIncompleto);
    }

    [Theory]
    [InlineDomainAutoData("10/03/2026")]
    [InlineDomainAutoData("2026-3-10")]
    [InlineDomainAutoData("20260310")]
    [InlineDomainAutoData("2026-03-10T00:00:00")]
    [InlineDomainAutoData("2026-02-30")]
    [InlineDomainAutoData("ontem")]
    public void Ler_Quando_InicioForaDoFormato_Deve_RecusarComDataInvalida(string inicioForaFormato, DateOnly fim)
    {
        Result<Maybe<Periodo>, ErroParaModelo> resultado = PeriodoSincronizacaoInformado.Ler(inicioForaFormato, Texto(fim));

        resultado.Should().FailWith(ErrosParaModelo.Sincronizacao.DataInvalida);
    }

    [Theory, DomainAutoData]
    public void Ler_Quando_FimForaDoFormato_Deve_RecusarComDataInvalida(DateOnly inicio)
    {
        string fimForaFormato = inicio.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        Result<Maybe<Periodo>, ErroParaModelo> resultado = PeriodoSincronizacaoInformado.Ler(Texto(inicio), fimForaFormato);

        resultado.Should().FailWith(ErrosParaModelo.Sincronizacao.DataInvalida);
    }

    [Theory, DomainAutoData]
    public void Ler_Quando_InicioDepoisDoFim_Deve_RecusarComPeriodoInvalido(DateOnly fim)
    {
        DateOnly diaSeguinteFim = fim.AddDays(1);

        Result<Maybe<Periodo>, ErroParaModelo> resultado = PeriodoSincronizacaoInformado.Ler(Texto(diaSeguinteFim), Texto(fim));

        resultado.Should().FailWith(ErrosParaModelo.Sincronizacao.PeriodoInvalido);
    }

    private static string Texto(DateOnly data) => data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
