using ControleFinanceiro.Domain.Importacoes;

namespace ControleFinanceiro.Domain.Tests.Importacoes;

/// <summary>
/// Os grupos da fonte dividem os casos sem sobra nem repetição: quem escolhe o comportamento por um grupo encontra
/// toda fonte do seu tipo em exatamente um subgrupo.
/// </summary>
public sealed class FonteImportacaoTests
{
    [Fact]
    public void Extratos_Deve_SerAUniaoSemRepeticaoDosExtratosComAContaNoArquivoEInformada()
    {
        FonteImportacao.ExtratosContaNoArquivo.Intersect(FonteImportacao.ExtratosContaInformada).Should().BeEmpty();
        FonteImportacao.ExtratosContaNoArquivo
            .Concat(FonteImportacao.ExtratosContaInformada)
            .Should().BeEquivalentTo(FonteImportacao.Extratos);
    }

    [Fact]
    public void Faturas_Deve_SerAUniaoSemRepeticaoDasFaturasComOVencimentoNoArquivoEInformado()
    {
        FonteImportacao.FaturasVencimentoNoArquivo.Intersect(FonteImportacao.FaturasVencimentoInformado).Should().BeEmpty();
        FonteImportacao.FaturasVencimentoNoArquivo
            .Concat(FonteImportacao.FaturasVencimentoInformado)
            .Should().BeEquivalentTo(FonteImportacao.Faturas);
    }

    [Fact]
    public void Contas_Deve_SerOsExtratosEAContaDoOpenFinance()
    {
        FonteImportacao.Contas.Should().BeEquivalentTo([.. FonteImportacao.Extratos, FonteImportacao.OpenFinanceConta]);
    }

    [Fact]
    public void Cartoes_Deve_SerAsFaturasEOCartaoDoOpenFinance()
    {
        FonteImportacao.Cartoes.Should().BeEquivalentTo([.. FonteImportacao.Faturas, FonteImportacao.OpenFinanceCartao]);
    }

    [Fact]
    public void List_Deve_SerAUniaoSemRepeticaoDosExtratosDasFaturasEDoOpenFinance()
    {
        FonteImportacao.Extratos
            .Concat(FonteImportacao.Faturas)
            .Concat(FonteImportacao.OpenFinance)
            .Should().OnlyHaveUniqueItems()
            .And.BeEquivalentTo(FonteImportacao.List);
    }
}
