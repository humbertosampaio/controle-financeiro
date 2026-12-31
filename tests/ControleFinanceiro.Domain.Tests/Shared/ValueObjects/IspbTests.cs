using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Shared.ValueObjects;

public sealed class IspbTests
{
    public static readonly TheoryData<string> IspbsValidos = new("00000000", "00012345", "99999999");
    public static readonly TheoryData<string?> IspbsInvalidos =
        new(null, "", "        ", "1234567", "123456789", "1234567X", "1234-567", " 12345678", "١٢٣٤٥٦٧٨");

    [Theory]
    [MemberData(nameof(IspbsValidos))]
    public void Criar_Quando_OitoDigitos_Deve_RetornarSucesso(string ispb)
    {
        Result<Ispb> result = Ispb.Criar(ispb);

        result.Should().Succeed().Which.Value.Should().Be(ispb);
    }

    [Theory]
    [MemberData(nameof(IspbsInvalidos))]
    public void Criar_Quando_Malformado_Deve_RetornarFalha(string? ispb)
    {
        Result<Ispb> result = Ispb.Criar(ispb);

        result.Should().FailWith("O ISPB deve ter 8 dígitos");
    }

    [Theory]
    [MemberData(nameof(IspbsValidos))]
    public void OperadorExplicito_Quando_ValorValido_Deve_RetornarInstancia(string ispb)
    {
        Ispb result = (Ispb)ispb;

        result.Value.Should().Be(ispb);
    }

    [Theory]
    [MemberData(nameof(IspbsInvalidos))]
    public void OperadorExplicito_Quando_ValorInvalido_Deve_LancarExcecao(string? ispb)
    {
        Func<Ispb> act = () => (Ispb)ispb;

        act.Should().ThrowExactly<ResultFailureException>();
    }
}
