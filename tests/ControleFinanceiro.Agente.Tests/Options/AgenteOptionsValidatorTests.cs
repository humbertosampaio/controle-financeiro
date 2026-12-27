using ControleFinanceiro.Agente.Options;
using ControleFinanceiro.Domain.Sugestoes;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.Agente.Tests.Options;

public sealed class AgenteOptionsValidatorTests
{
    private const string Modelo = "modelo";

    private readonly AgenteOptionsValidator _sut = new();

    [Fact]
    public void Validate_Quando_ComModeloEPadroesSecao_Deve_Passar()
    {
        TestValidationResult<AgenteOptions> resultado = _sut.TestValidate(new AgenteOptions { Modelo = Modelo });

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Validate_Quando_SemModelo_Deve_RetornarErroNoModelo(string? modelo)
    {
        TestValidationResult<AgenteOptions> resultado = _sut.TestValidate(new AgenteOptions { Modelo = modelo! });

        resultado
            .ShouldHaveValidationErrorFor(o => o.Modelo)
            .WithErrorMessage("'Modelo' deve ser informado.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_Quando_MaximoIteracoesNaoPositivo_Deve_RetornarErroNoMaximoIteracoes(int maximoIteracoes)
    {
        AgenteOptions opcoes = new() { Modelo = Modelo, MaximoIteracoes = maximoIteracoes };

        TestValidationResult<AgenteOptions> resultado = _sut.TestValidate(opcoes);

        resultado
            .ShouldHaveValidationErrorFor(o => o.MaximoIteracoes)
            .WithErrorMessage("'Maximo Iteracoes' deve ser superior a '0'.");
    }

    [Fact]
    public void Validate_Quando_UmaIteracao_Deve_NaoRetornarErroNoMaximoIteracoes()
    {
        TestValidationResult<AgenteOptions> resultado = _sut.TestValidate(new AgenteOptions { Modelo = Modelo, MaximoIteracoes = 1 });

        resultado.ShouldNotHaveValidationErrorFor(o => o.MaximoIteracoes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_Quando_MaximoTokensNaoPositivo_Deve_RetornarErroNoMaximoTokens(int maximoTokens)
    {
        AgenteOptions opcoes = new() { Modelo = Modelo, MaximoTokens = maximoTokens };

        TestValidationResult<AgenteOptions> resultado = _sut.TestValidate(opcoes);

        resultado
            .ShouldHaveValidationErrorFor(o => o.MaximoTokens)
            .WithErrorMessage("'Maximo Tokens' deve ser superior a '0'.");
    }

    [Fact]
    public void Validate_Quando_UmToken_Deve_NaoRetornarErroNoMaximoTokens()
    {
        TestValidationResult<AgenteOptions> resultado = _sut.TestValidate(new AgenteOptions { Modelo = Modelo, MaximoTokens = 1 });

        resultado.ShouldNotHaveValidationErrorFor(o => o.MaximoTokens);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Validate_Quando_LimiarVazio_Deve_PassarSemLimiar(string? limiar)
    {
        AgenteOptions opcoes = new() { Modelo = Modelo, LimiarVinculoAutomatico = limiar };

        _sut.TestValidate(opcoes).ShouldNotHaveAnyValidationErrors();
        opcoes.ObterLimiarVinculoAutomatico().Should().HaveNoValue();
    }

    [Theory]
    [InlineData("Média")]
    [InlineData("Media")]
    [InlineData("media")]
    public void Validate_Quando_LimiarMedia_Deve_LerSemCaixaNemAcento(string limiar)
    {
        AgenteOptions opcoes = new() { Modelo = Modelo, LimiarVinculoAutomatico = limiar };

        _sut.TestValidate(opcoes).ShouldNotHaveAnyValidationErrors();
        opcoes.ObterLimiarVinculoAutomatico().Should().HaveValue(NivelConfianca.Media);
    }

    [Fact]
    public void Validate_Quando_LimiarAlta_Deve_LerONivel()
    {
        AgenteOptions opcoes = new() { Modelo = Modelo, LimiarVinculoAutomatico = "Alta" };

        _sut.TestValidate(opcoes).ShouldNotHaveAnyValidationErrors();
        opcoes.ObterLimiarVinculoAutomatico().Should().HaveValue(NivelConfianca.Alta);
    }

    [Theory]
    [InlineData("Baixa")]
    [InlineData("Altíssima")]
    [InlineData("2")]
    public void Validate_Quando_LimiarNaoPermiteVinculoAutomatico_Deve_RetornarErroNoLimiar(string limiar)
    {
        AgenteOptions opcoes = new() { Modelo = Modelo, LimiarVinculoAutomatico = limiar };

        TestValidationResult<AgenteOptions> resultado = _sut.TestValidate(opcoes);

        resultado
            .ShouldHaveValidationErrorFor(o => o.LimiarVinculoAutomatico)
            .WithErrorMessage("'Limiar Vinculo Automatico' deve ser Média ou Alta, ou vazio para não vincular sem perguntar.");
        opcoes.ObterLimiarVinculoAutomatico().Should().HaveNoValue();
    }
}
