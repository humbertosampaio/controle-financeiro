using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;

namespace ControleFinanceiro.WebApi.Tests.Importacoes.ImportarExtrato;

/// <summary>
/// Cada endpoint escolhe o leitor pela fonte da rota: o validator aceita as fontes do seu tipo (extrato ou fatura), e
/// cada subgrupo do tipo tem o seu leitor: o extrato com a conta no arquivo e a fatura com o vencimento no arquivo vão ao
/// leitor que só recebe o arquivo, o extrato de conta informada, ao que recebe o sufixo, e a fatura de vencimento
/// informado, ao que recebe o vencimento. Uma fonte sem leitor no container da API daria 500.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class ImportarExtratoLeitoresTests
{
    private readonly ApiComPostgresFixture _api;

    public ImportarExtratoLeitoresTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    [Fact]
    public void Api_Deve_RegistrarUmLeitorDeExtratoParaCadaFonteComContaNoArquivo()
    {
        IReadOnlyList<ILeitorExtrato> leitores = _api.ObterServicos<ILeitorExtrato>();

        leitores.Select(l => l.Fonte).Should().BeEquivalentTo(FonteImportacao.ExtratosContaNoArquivo);
    }

    [Fact]
    public void Api_Deve_RegistrarUmLeitorDeContaInformadaParaCadaFonteDeContaInformada()
    {
        IReadOnlyList<ILeitorExtratoContaInformada> leitores = _api.ObterServicos<ILeitorExtratoContaInformada>();

        leitores.Select(l => l.Fonte).Should().BeEquivalentTo(FonteImportacao.ExtratosContaInformada);
    }

    [Fact]
    public void Api_Deve_RegistrarUmLeitorDeFaturaParaCadaFonteComVencimentoNoArquivo()
    {
        IReadOnlyList<ILeitorFatura> leitores = _api.ObterServicos<ILeitorFatura>();

        leitores.Select(l => l.Fonte).Should().BeEquivalentTo(FonteImportacao.FaturasVencimentoNoArquivo);
    }

    [Fact]
    public void Api_Deve_RegistrarUmLeitorDeVencimentoInformadoParaCadaFonteDeVencimentoInformado()
    {
        IReadOnlyList<ILeitorFaturaVencimentoInformado> leitores = _api.ObterServicos<ILeitorFaturaVencimentoInformado>();

        leitores.Select(l => l.Fonte).Should().BeEquivalentTo(FonteImportacao.FaturasVencimentoInformado);
    }
}
