using ControleFinanceiro.Agente.Options;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.Agente.Tests.Options;

public sealed class ServidorMcpOptionsValidatorTests
{
    /// <summary>Um arquivo que sempre existe: o assembly destes testes.</summary>
    private static readonly string _dllExistente = typeof(ServidorMcpOptionsValidatorTests).Assembly.Location;

    private static readonly Uri _url = new("http://localhost:5000/mcp");

    private readonly ServidorMcpOptionsValidator _sut = new();

    [Fact]
    public void Validate_Quando_CaminhoDllExistente_Deve_Passar()
    {
        TestValidationResult<ServidorMcpOptions> resultado = _sut.TestValidate(new ServidorMcpOptions { CaminhoDll = _dllExistente });

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_Quando_SemCaminhoDllNemUrl_Deve_RetornarErroNoCaminhoDll()
    {
        TestValidationResult<ServidorMcpOptions> resultado = _sut.TestValidate(new ServidorMcpOptions());

        resultado
            .ShouldHaveValidationErrorFor(o => o.CaminhoDll)
            .WithErrorMessage("'Caminho Dll' deve ser informado.");
    }

    [Fact]
    public void Validate_Quando_CaminhoDllInexistente_Deve_RetornarErroNoCaminhoDll()
    {
        string inexistente = Path.Combine(Path.GetDirectoryName(_dllExistente)!, "nao-existe.dll");

        TestValidationResult<ServidorMcpOptions> resultado = _sut.TestValidate(new ServidorMcpOptions { CaminhoDll = inexistente });

        resultado
            .ShouldHaveValidationErrorFor(o => o.CaminhoDll)
            .WithErrorMessage("'Caminho Dll' deve apontar para um arquivo existente: publique o servidor com pwsh scripts/PublicarMcp.ps1.");
    }

    [Fact]
    public void Validate_Quando_ApenasUrl_Deve_RetornarErroNaUrl()
    {
        TestValidationResult<ServidorMcpOptions> resultado = _sut.TestValidate(new ServidorMcpOptions { Url = _url });

        resultado
            .ShouldHaveValidationErrorFor(o => o.Url)
            .WithErrorMessage("'Url' deve estar null.");
        resultado.ShouldNotHaveValidationErrorFor(o => o.CaminhoDll);
    }

    [Fact]
    public void Validate_Quando_CaminhoDllEUrl_Deve_RetornarErroNaUrl()
    {
        TestValidationResult<ServidorMcpOptions> resultado =
            _sut.TestValidate(new ServidorMcpOptions { CaminhoDll = _dllExistente, Url = _url });

        resultado.ShouldHaveValidationErrorFor(o => o.Url);
        resultado.ShouldNotHaveValidationErrorFor(o => o.CaminhoDll);
    }
}
