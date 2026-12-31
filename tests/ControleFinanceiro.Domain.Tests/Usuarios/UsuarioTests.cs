using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

namespace ControleFinanceiro.Domain.Tests.Usuarios;

public sealed class UsuarioTests
{
    [Theory, DomainAutoData]
    public void Criar_Deve_GuardarOsDescontosSalariais(TextoObrigatorio nome, ReaisNaoNegativo rendaBruta, DescontoSalarial primeiro, DescontoSalarial segundo)
    {
        Usuario sut = Usuario.Criar(nome, rendaBruta, [primeiro, segundo]);

        sut.DescontosSalariais.Should().Equal(primeiro, segundo);
    }

    [Theory, DomainAutoData]
    public void RendaLiquida_Quando_SemDescontos_Deve_RetornarRendaBruta(TextoObrigatorio nome, ReaisNaoNegativo rendaBruta)
    {
        Usuario sut = Usuario.Criar(nome, rendaBruta, descontosSalariais: []);

        decimal result = sut.RendaLiquida;

        result.Should().Be(rendaBruta);
    }

    [Fact]
    public void RendaLiquida_Quando_ComDescontos_Deve_RetornarRendaBrutaMenosSomaDosValores()
    {
        ReaisNaoNegativo rendaBruta = (ReaisNaoNegativo)1000m;
        DescontoSalarial desconto1 = DescontoSalarial.Criar((TextoObrigatorio)"INSS", (ReaisNaoNegativo)100m);
        DescontoSalarial desconto2 = DescontoSalarial.Criar((TextoObrigatorio)"IR", (ReaisNaoNegativo)50m);
        Usuario sut = Usuario.Criar((TextoObrigatorio)"Nome", rendaBruta, [desconto1, desconto2]);

        decimal result = sut.RendaLiquida;

        result.Should().Be(850m);
    }

    [Theory]
    [InlineDomainAutoData("PIX ENVIADO FULANO FICTICIO")]
    [InlineDomainAutoData("FICTICIO, FULANO")]
    public void EhMencionadoEm_Quando_TodasAsPalavrasDoNome_Deve_SerVerdadeiro(string texto, ReaisNaoNegativo rendaBruta)
    {
        Usuario sut = Usuario.Criar((TextoObrigatorio)"Fulano Fictício", rendaBruta, descontosSalariais: []);

        sut.EhMencionadoEm((TextoNormalizado)texto).Should().BeTrue();
    }

    [Theory]
    [InlineDomainAutoData("PIX ENVIADO FULANO")]
    [InlineDomainAutoData("FULANO FICTICIOSO")]
    public void EhMencionadoEm_Quando_FaltaPalavraDoNome_Deve_SerFalso(string texto, ReaisNaoNegativo rendaBruta)
    {
        Usuario sut = Usuario.Criar((TextoObrigatorio)"Fulano Fictício", rendaBruta, descontosSalariais: []);

        sut.EhMencionadoEm((TextoNormalizado)texto).Should().BeFalse();
    }

    [Theory]
    [InlineDomainAutoData("Fulano")]
    [InlineDomainAutoData("Fulano Fulano")]
    [InlineDomainAutoData("-")]
    public void EhMencionadoEm_Quando_NomeSemDuasPalavras_Deve_SerFalso(string nome, ReaisNaoNegativo rendaBruta)
    {
        Usuario sut = Usuario.Criar((TextoObrigatorio)nome, rendaBruta, descontosSalariais: []);

        sut.EhMencionadoEm((TextoNormalizado)$"PIX ENVIADO {nome}").Should().BeFalse();
    }

    [Theory]
    [InlineDomainAutoData("fulano")]
    [InlineDomainAutoData("FICTICIO, FULANO")]
    [InlineDomainAutoData("Fulano da Silva Fictício")]
    [InlineDomainAutoData("FULANODASILVAFICTICIO")]
    [InlineDomainAutoData("Silva-Ficticio")]
    [InlineDomainAutoData("silvaficticio")]
    [InlineDomainAutoData("-")]
    public void NomeContem_Quando_SoTrazPalavrasDoNome_Deve_SerVerdadeiro(string texto, ReaisNaoNegativo rendaBruta)
    {
        Usuario sut = Usuario.Criar((TextoObrigatorio)"Fulano da Silva Fictício", rendaBruta, descontosSalariais: []);

        sut.NomeContem((TextoNormalizado)texto).Should().BeTrue();
    }

    [Theory]
    [InlineDomainAutoData("Fulano Fictício Serviços")]
    [InlineDomainAutoData("Fula")]
    [InlineDomainAutoData("FULANODASILVAFICTICIOLTDA")]
    [InlineDomainAutoData("FICTICIOFULANO")]
    public void NomeContem_Quando_TrazAlgoForaDoNome_Deve_SerFalso(string texto, ReaisNaoNegativo rendaBruta)
    {
        Usuario sut = Usuario.Criar((TextoObrigatorio)"Fulano da Silva Fictício", rendaBruta, descontosSalariais: []);

        sut.NomeContem((TextoNormalizado)texto).Should().BeFalse();
    }
}
