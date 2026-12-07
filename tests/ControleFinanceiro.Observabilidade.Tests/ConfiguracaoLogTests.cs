using Microsoft.Extensions.Configuration;

namespace ControleFinanceiro.Observabilidade.Tests;

public sealed class ConfiguracaoLogTests
{
    [Fact]
    public void Falhas_Quando_SinksComNome_Deve_SerVazia()
    {
        IConfiguration configuracao = Configuracao(new Dictionary<string, string?>
        {
            ["Serilog:WriteTo:Console:Name"] = "Console",
            ["Serilog:WriteTo:Arquivo:Name"] = "Async",
            ["Serilog:WriteTo:Arquivo:Args:configure:0:Name"] = "File",
        });

        ConfiguracaoLog.Falhas(configuracao).Should().BeEmpty();
    }

    [Fact]
    public void Falhas_Quando_SemSecaoDosSinks_Deve_SerVazia()
    {
        ConfiguracaoLog.Falhas(Configuracao([])).Should().BeEmpty();
    }

    // O que sobra de um sink tirado do appsettings.json, como a chave de API nos User Secrets.
    [Fact]
    public void Falhas_Quando_SinkSemNome_Deve_ApontarAChaveSemOValor()
    {
        const string ChaveApi = "chave-de-api-ficticia";
        IConfiguration configuracao = Configuracao(new Dictionary<string, string?>
        {
            ["Serilog:WriteTo:Console:Name"] = "Console",
            ["Serilog:WriteTo:Seq:Args:apiKey"] = ChaveApi,
        });

        IReadOnlyList<string> result = ConfiguracaoLog.Falhas(configuracao);

        result.Should().Equal(
            "Serilog:WriteTo:Seq:Name: o sink não tem o nome. Declare o sink completo no appsettings.json ou tire a configuração que sobrou nos User Secrets ou nas variáveis de ambiente.");
        result.Should().NotContain(falha => falha.Contains(ChaveApi, StringComparison.Ordinal));
    }

    private static IConfiguration Configuracao(Dictionary<string, string?> valores) =>
        new ConfigurationBuilder().AddInMemoryCollection(valores).Build();
}
