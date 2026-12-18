using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.WebApi.Endpoints.Importacoes.ImportarFatura;
using ControleFinanceiro.WebApi.Endpoints.Importacoes.PreVisualizarFatura;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Importacoes.PreVisualizarFatura;

/// <summary>
/// Testes de unidade, sem API nem banco: as regras que o validator acrescenta. Que cada regra está ligada ao
/// campo certo, o teste de integração do endpoint confere.
/// </summary>
public sealed class PreVisualizarFaturaValidatorTests
{
    private readonly PreVisualizarFaturaValidator _sut = new();

    [Theory, ApiAutoData]
    public void Validate_Quando_RequisicaoValida_Deve_Passar(PreVisualizarFaturaRequest requisicao)
    {
        TestValidationResult<PreVisualizarFaturaRequest> resultado = _sut.TestValidate(requisicao);

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_IdUsuarioVazio_Deve_RetornarErroNoIdUsuario(PreVisualizarFaturaRequest requisicao)
    {
        TestValidationResult<PreVisualizarFaturaRequest> resultado = _sut.TestValidate(requisicao with { IdUsuario = Guid.Empty });

        resultado.ShouldHaveValidationErrorFor(r => r.IdUsuario);
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_FonteDaFaturaDoMercadoPago_Deve_Passar(PreVisualizarFaturaRequest requisicao)
    {
        TestValidationResult<PreVisualizarFaturaRequest> resultado = _sut.TestValidate(
            requisicao with { Fonte = FonteImportacao.MercadoPagoCartaoCsv, DataVencimento = null });

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_FonteSemVencimentoNoArquivoESemVencimento_Deve_RetornarErroNoVencimento(PreVisualizarFaturaRequest requisicao)
    {
        TestValidationResult<PreVisualizarFaturaRequest> resultado = _sut.TestValidate(requisicao with { DataVencimento = null });

        resultado.ShouldHaveValidationErrorFor(r => r.DataVencimento)
            .WithErrorMessage(ImportarFaturaValidator.MensagemVencimentoObrigatorio);
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_FonteComVencimentoNoArquivoEComVencimento_Deve_RetornarErroNoVencimento(PreVisualizarFaturaRequest requisicao)
    {
        TestValidationResult<PreVisualizarFaturaRequest> resultado = _sut.TestValidate(
            requisicao with { Fonte = FonteImportacao.MercadoPagoCartaoCsv });

        resultado.ShouldHaveValidationErrorFor(r => r.DataVencimento)
            .WithErrorMessage(ImportarFaturaValidator.MensagemVencimentoNoArquivo);
    }

    [Theory]
    [InlineApiAutoData("")]
    [InlineApiAutoData("c6-conta-csv")]
    [InlineApiAutoData("C6-CARTAO-CSV")]
    public void Validate_Quando_FonteQueNaoEDeFatura_Deve_RetornarErroNaFonte(string fonte, PreVisualizarFaturaRequest requisicao)
    {
        TestValidationResult<PreVisualizarFaturaRequest> resultado = _sut.TestValidate(requisicao with { Fonte = fonte });

        resultado.ShouldHaveValidationErrorFor(r => r.Fonte);
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_SemArquivo_Deve_RetornarErroNoArquivo(PreVisualizarFaturaRequest requisicao)
    {
        TestValidationResult<PreVisualizarFaturaRequest> resultado = _sut.TestValidate(requisicao with { Arquivo = null });

        resultado.ShouldHaveValidationErrorFor(r => r.Arquivo);
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_ArquivoNoTamanhoMaximo_Deve_Passar(PreVisualizarFaturaRequest requisicao)
    {
        TestValidationResult<PreVisualizarFaturaRequest> resultado = _sut.TestValidate(
            requisicao with { Arquivo = ArquivoFormulario.ComTamanho(PreVisualizarFaturaValidator.TamanhoMaximoArquivo) });

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_ArquivoAcimaDoTamanhoMaximo_Deve_RetornarErroNoArquivo(PreVisualizarFaturaRequest requisicao)
    {
        TestValidationResult<PreVisualizarFaturaRequest> resultado = _sut.TestValidate(
            requisicao with { Arquivo = ArquivoFormulario.ComTamanho(PreVisualizarFaturaValidator.TamanhoMaximoArquivo + 1) });

        resultado.ShouldHaveValidationErrorFor(r => r.Arquivo);
    }
}
