using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.WebApi.Endpoints.Importacoes.Sincronizar;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Importacoes.Sincronizar;

/// <summary>
/// Testes de unidade, sem API nem banco: as regras do período escolhido, os dois campos ou nenhum e o início até o fim.
/// Que cada regra está ligada ao campo certo, o teste de integração do endpoint confere.
/// </summary>
public sealed class SincronizarValidatorTests
{
    private readonly SincronizarValidator _sut = new();

    [Fact]
    public void Validate_Quando_SemPeriodo_Deve_Passar()
    {
        TestValidationResult<SincronizarRequest> resultado = _sut.TestValidate(new SincronizarRequest());

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory, DomainAutoData]
    public void Validate_Quando_PeriodoCompleto_Deve_Passar(Periodo periodo)
    {
        SincronizarRequest requisicao = new() { Inicio = periodo.Inicio, Fim = periodo.Fim };

        TestValidationResult<SincronizarRequest> resultado = _sut.TestValidate(requisicao);

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory, DomainAutoData]
    public void Validate_Quando_ApenasInicio_Deve_RetornarErroNoFim(DateOnly inicio)
    {
        SincronizarRequest requisicao = new() { Inicio = inicio };

        TestValidationResult<SincronizarRequest> resultado = _sut.TestValidate(requisicao);

        resultado.ShouldHaveValidationErrorFor(r => r.Fim).WithErrorMessage("Informe o fim do período junto com o início");
        resultado.ShouldNotHaveValidationErrorFor(r => r.Inicio);
    }

    [Theory, DomainAutoData]
    public void Validate_Quando_ApenasFim_Deve_RetornarErroNoInicio(DateOnly fim)
    {
        SincronizarRequest requisicao = new() { Fim = fim };

        TestValidationResult<SincronizarRequest> resultado = _sut.TestValidate(requisicao);

        resultado.ShouldHaveValidationErrorFor(r => r.Inicio).WithErrorMessage("Informe o início do período junto com o fim");
        resultado.ShouldNotHaveValidationErrorFor(r => r.Fim);
    }

    [Theory, DomainAutoData]
    public void Validate_Quando_InicioDepoisDoFim_Deve_RetornarErroNoInicio(DateOnly fim)
    {
        SincronizarRequest requisicao = new() { Inicio = fim.AddDays(1), Fim = fim };

        TestValidationResult<SincronizarRequest> resultado = _sut.TestValidate(requisicao);

        resultado.ShouldHaveValidationErrorFor(r => r.Inicio).WithErrorMessage("O início do período não pode ser depois do fim.");
        resultado.ShouldNotHaveValidationErrorFor(r => r.Fim);
    }
}
