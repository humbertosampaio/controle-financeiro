using ControleFinanceiro.WebApi.Endpoints.Despesas.AlterarRecorrente;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Despesas.AlterarRecorrente;

/// <summary>
/// Testes de unidade, sem API nem banco: o valor, a margem, a categoria e o início podem vir sozinhos, um deles é
/// obrigatório e o valor é maior que zero. O resto delega aos value objects e aos ids, já testados no domínio.
/// </summary>
public sealed class AlterarDespesaRecorrenteValidatorTests
{
    private readonly AlterarDespesaRecorrenteValidator _sut = new();

    /// <summary>O zero, o que o arredondamento para centavos leva a zero e o negativo.</summary>
    public static TheoryData<decimal> ValoresNaoMaioresQueZero => new(0m, 0.004m, -0.01m);

    /// <summary>O menor valor aceito, um centavo, e o que o arredondamento leva a ele.</summary>
    public static TheoryData<decimal> MenoresValoresAceitos => new(0.01m, 0.005m);

    [Theory, ApiAutoData]
    public void Validate_Quando_ApenasValor_Deve_Passar(Guid idUsuario, Guid idRecorrente, AlterarDespesaRecorrenteRequest requisicao)
    {
        TestValidationResult<AlterarDespesaRecorrenteRequest> resultado = _sut.TestValidate(
            requisicao with { IdUsuario = idUsuario, IdDespesaRecorrente = idRecorrente, MargemValor = null, Inicio = null });

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory, MemberData(nameof(ValoresNaoMaioresQueZero))]
    public void Validate_Quando_ValorNaoMaiorQueZero_Deve_RetornarErroNoValor(decimal valor)
    {
        TestValidationResult<AlterarDespesaRecorrenteRequest> resultado = _sut.TestValidate(
            new AlterarDespesaRecorrenteRequest { Valor = valor });

        resultado.ShouldHaveValidationErrorFor(r => r.Valor);
    }

    [Theory, MemberData(nameof(MenoresValoresAceitos))]
    public void Validate_Quando_MenorValorAceito_Deve_NaoRetornarErroNoValor(decimal valor)
    {
        TestValidationResult<AlterarDespesaRecorrenteRequest> resultado = _sut.TestValidate(
            new AlterarDespesaRecorrenteRequest { Valor = valor });

        resultado.ShouldNotHaveValidationErrorFor(r => r.Valor);
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_ApenasMargem_Deve_Passar(Guid idUsuario, Guid idRecorrente, AlterarDespesaRecorrenteRequest requisicao)
    {
        TestValidationResult<AlterarDespesaRecorrenteRequest> resultado = _sut.TestValidate(
            requisicao with { IdUsuario = idUsuario, IdDespesaRecorrente = idRecorrente, Valor = null, Inicio = null });

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_ApenasCategoria_Deve_Passar(Guid idUsuario, Guid idRecorrente, Guid idCategoria)
    {
        TestValidationResult<AlterarDespesaRecorrenteRequest> resultado = _sut.TestValidate(
            new AlterarDespesaRecorrenteRequest { IdUsuario = idUsuario, IdDespesaRecorrente = idRecorrente, IdCategoria = idCategoria });

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_ApenasInicio_Deve_Passar(Guid idUsuario, Guid idRecorrente, AlterarDespesaRecorrenteRequest requisicao)
    {
        TestValidationResult<AlterarDespesaRecorrenteRequest> resultado = _sut.TestValidate(
            requisicao with { IdUsuario = idUsuario, IdDespesaRecorrente = idRecorrente, Valor = null, MargemValor = null });

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_SemNenhumCampo_Deve_RetornarErroGeral(Guid idUsuario, Guid idRecorrente)
    {
        TestValidationResult<AlterarDespesaRecorrenteRequest> resultado = _sut.TestValidate(
            new AlterarDespesaRecorrenteRequest { IdUsuario = idUsuario, IdDespesaRecorrente = idRecorrente });

        resultado.ShouldHaveValidationErrorFor("generalErrors").Only();
    }
}
