using ControleFinanceiro.WebApi.Endpoints.Despesas.AlterarRecorrente;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Despesas.AlterarRecorrente;

/// <summary>
/// Testes de unidade, sem API nem banco: o valor, a margem, a categoria e o início podem vir sozinhos, um deles é
/// obrigatório e o valor tem teto. O resto delega aos value objects e aos ids, já testados no domínio.
/// </summary>
public sealed class AlterarDespesaRecorrenteValidatorTests
{
    private readonly AlterarDespesaRecorrenteValidator _sut = new();

    [Theory, ApiAutoData]
    public void Validate_Quando_ApenasValor_Deve_Passar(Guid idUsuario, Guid idRecorrente, AlterarDespesaRecorrenteRequest requisicao)
    {
        TestValidationResult<AlterarDespesaRecorrenteRequest> resultado = _sut.TestValidate(
            requisicao with { IdUsuario = idUsuario, IdDespesaRecorrente = idRecorrente, MargemValor = null, Inicio = null });

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_Quando_ValorAcimaTeto_Deve_RetornarErroNoValor()
    {
        TestValidationResult<AlterarDespesaRecorrenteRequest> resultado = _sut.TestValidate(
            new AlterarDespesaRecorrenteRequest { Valor = 1_000_000_000_000m });

        resultado.ShouldHaveValidationErrorFor(r => r.Valor);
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
