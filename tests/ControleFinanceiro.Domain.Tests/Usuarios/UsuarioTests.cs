using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Tests.Usuarios;

public sealed class UsuarioTests
{
    [Theory]
    [InlineData("fulano")]
    [InlineData("FICTICIO, FULANO")]
    [InlineData("Fulano da Silva Fictício")]
    [InlineData("FULANODASILVAFICTICIO")]
    [InlineData("Silva-Ficticio")]
    [InlineData("silvaficticio")]
    [InlineData("-")]
    public void NomeContem_Quando_SoTrazPalavrasDoNome_Deve_SerVerdadeiro(string texto)
    {
        Usuario sut = Usuario.Criar((TextoObrigatorio)"Fulano da Silva Fictício");

        sut.NomeContem((TextoNormalizado)texto).Should().BeTrue();
    }

    [Theory]
    [InlineData("Fulano Fictício Serviços")]
    [InlineData("Fula")]
    [InlineData("FULANODASILVAFICTICIOLTDA")]
    [InlineData("FICTICIOFULANO")]
    public void NomeContem_Quando_TrazAlgoForaDoNome_Deve_SerFalso(string texto)
    {
        Usuario sut = Usuario.Criar((TextoObrigatorio)"Fulano da Silva Fictício");

        sut.NomeContem((TextoNormalizado)texto).Should().BeFalse();
    }
}
