using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Tests.Shared.ValueObjects;

public sealed class TextoNormalizadoTests
{
    [Theory]
    [InlineData("Padaria São João", "PADARIA SAO JOAO")]
    [InlineData("  padaria   sao\tjoao ", "PADARIA SAO JOAO")]
    [InlineData("AÇOUGUE BÜRGER", "ACOUGUE BURGER")]
    public void Criar_Deve_NormalizarSemAcentosEspacosRepetidosECaixa(string texto, string esperado)
    {
        TextoNormalizado result = TextoNormalizado.Criar(texto);

        result.Value.Should().Be(esperado);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("́")]
    public void Criar_Quando_SemLetras_Deve_RetornarTextoVazio(string? texto)
    {
        TextoNormalizado result = TextoNormalizado.Criar(texto);

        result.Value.Should().BeEmpty();
    }

    [Fact]
    public void ConversaoTextoObrigatorio_Deve_NormalizarOTexto()
    {
        TextoNormalizado result = (TextoNormalizado)(TextoObrigatorio)"Saúde";

        result.Should().Be((TextoNormalizado)"SAUDE");
    }

    [Fact]
    public void ConversaoString_Deve_NormalizarOTexto()
    {
        TextoNormalizado result = (TextoNormalizado)" saúde ";

        result.Value.Should().Be("SAUDE");
    }

    [Theory]
    [InlineData("PIX ENVIADO LOJA FICTICIA", "loja fictícia")]
    [InlineData("LOJA FICTICIA", "LOJA FICTICIA")]
    public void Contem_Quando_OutroNoTexto_Deve_SerVerdadeiro(string texto, string outro)
    {
        TextoNormalizado sut = (TextoNormalizado)texto;

        sut.Contem((TextoNormalizado)outro).Should().BeTrue();
    }

    [Theory]
    [InlineData("PIX ENVIADO LOJA", "LOJA FICTICIA")]
    [InlineData("LOJA", "LOJA FICTICIA")]
    public void Contem_Quando_OutroForaDoTexto_Deve_SerFalso(string texto, string outro)
    {
        TextoNormalizado sut = (TextoNormalizado)texto;

        sut.Contem((TextoNormalizado)outro).Should().BeFalse();
    }

    [Theory]
    [InlineData("PIX ENVIADO FULANO FICTICIO SILVA", "Fulano Fictício Silva")]
    [InlineData("SILVA, FULANO FICTICIO", "Fulano Fictício Silva")]
    [InlineData("PIX-FULANO/SILVA", "Fulano Silva")]
    [InlineData("FULANO FICTICIO SILVA", "Fulano Silva")]
    [InlineData("FULANO SILVA", "")]
    public void ContemPalavras_Quando_TodasNoTexto_Deve_SerVerdadeiro(string texto, string outro)
    {
        TextoNormalizado sut = (TextoNormalizado)texto;

        sut.ContemPalavras((TextoNormalizado)outro).Should().BeTrue();
    }

    [Theory]
    [InlineData("PIX ENVIADO FULANO", "Fulano Silva")]
    [InlineData("FULANO SILVANO", "Fulano Silva")]
    [InlineData("FULANOSILVA", "Fulano Silva")]
    [InlineData("FULANO SILVA2", "Fulano Silva")]
    [InlineData("", "Fulano")]
    public void ContemPalavras_Quando_FaltaPalavraInteira_Deve_SerFalso(string texto, string outro)
    {
        TextoNormalizado sut = (TextoNormalizado)texto;

        sut.ContemPalavras((TextoNormalizado)outro).Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" - / ")]
    public void QuantidadePalavras_Quando_SemLetraNemNumero_Deve_SerZero(string texto)
    {
        TextoNormalizado sut = (TextoNormalizado)texto;

        sut.QuantidadePalavras.Should().Be(0);
    }

    [Theory]
    [InlineData("Fulano")]
    [InlineData("Fulano FULANO")]
    public void QuantidadePalavras_Quando_MesmaPalavra_Deve_ContarUmaVez(string texto)
    {
        TextoNormalizado sut = (TextoNormalizado)texto;

        sut.QuantidadePalavras.Should().Be(1);
    }

    [Fact]
    public void QuantidadePalavras_Quando_PontuacaoEntrePalavras_Deve_ContarCadaUma()
    {
        TextoNormalizado sut = (TextoNormalizado)"Fulano Fictício-Silva";

        sut.QuantidadePalavras.Should().Be(3);
    }

    [Theory]
    [InlineData("A.B.C.")]
    [InlineData("A B C")]
    [InlineData("AB-C")]
    [InlineData("ABC")]
    public void SemSeparadores_Deve_JuntarAsLetrasEOsDigitos(string texto)
    {
        TextoNormalizado sut = (TextoNormalizado)texto;

        sut.SemSeparadores.Should().Be((TextoNormalizado)"ABC");
    }

    [Theory]
    [InlineData("ABC", "A.B.C.")]
    [InlineData("ABC", "A B C")]
    [InlineData("A.B.C.", "ABC")]
    [InlineData("A.B.C.", "A B C")]
    [InlineData("A B C", "ABC")]
    [InlineData("A B C", "A.B.C.")]
    [InlineData("PIX RECEBIDO A.B.C. SERVICOS", "ABC")]
    [InlineData("PIX A ABC", "ABC")]
    [InlineData("PIX A A B C", "ABC")]
    [InlineData("ABC SERVICOS LTDA", "abc serviços")]
    public void ContemSequencia_Quando_PalavrasSeguidasFormamOOutro_Deve_SerVerdadeiro(string texto, string outro)
    {
        TextoNormalizado sut = (TextoNormalizado)texto;

        sut.ContemSequencia((TextoNormalizado)outro).Should().BeTrue();
    }

    [Theory]
    [InlineData("ABCD", "ABC")]
    [InlineData("A B CD", "ABC")]
    [InlineData("XABC", "ABC")]
    [InlineData("ABC2", "ABC")]
    [InlineData("A PIX B C", "ABC")]
    [InlineData("C B A", "ABC")]
    [InlineData("PIX A B", "ABC")]
    [InlineData("", "ABC")]
    public void ContemSequencia_Quando_PalavrasNaoFormamOOutro_Deve_SerFalso(string texto, string outro)
    {
        TextoNormalizado sut = (TextoNormalizado)texto;

        sut.ContemSequencia((TextoNormalizado)outro).Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" - / ")]
    public void ContemSequencia_Quando_OutroSemPalavras_Deve_SerFalso(string outro)
    {
        TextoNormalizado sut = (TextoNormalizado)"PIX ABC";

        sut.ContemSequencia((TextoNormalizado)outro).Should().BeFalse();
    }
}
