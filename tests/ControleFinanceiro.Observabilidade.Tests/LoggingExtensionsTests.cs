using ControleFinanceiro.Tests.Shared;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace ControleFinanceiro.Observabilidade.Tests;

/// <summary>A chave de ingestão do Seq, lida pelo <c>AddLogging</c> de <c>Seq:ApiKey</c> e entregue ao sink do Serilog.</summary>
[Collection(LogGlobalCollection.Nome)]
public sealed class LoggingExtensionsTests : IDisposable
{
    private readonly SeqFalso _seq = new();

    public void Dispose() => _seq.Dispose();

    [Theory, AutoData]
    public async Task AddLogging_Quando_ApiKeySeq_Deve_MandarAoSeqComAChave(string apiKey)
    {
        await RegistrarAsync(new Dictionary<string, string?> { ["Seq:ApiKey"] = apiKey });

        _seq.Requisicoes.Should().NotBeEmpty().And.OnlyContain(requisicao => requisicao.ApiKey == apiKey);
    }

    [Theory, AutoData]
    public async Task AddLogging_Quando_ApenasApiKeyNoSink_Deve_MandarAoSeqSemChave(string apiKey)
    {
        await RegistrarAsync(new Dictionary<string, string?> { ["Serilog:WriteTo:Seq:Args:apiKey"] = apiKey });

        _seq.Requisicoes.Should().NotBeEmpty().And.OnlyContain(requisicao => requisicao.ApiKey == null);
    }

    [Theory, AutoData]
    public async Task AddLogging_Quando_SemSinkSeq_Deve_NaoCriarAChaveNoSink(string apiKey)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = Environments.Production,
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Seq:ApiKey"] = apiKey });

        builder.AddLogging();
        await Log.CloseAndFlushAsync();

        builder.Configuration.GetSection("Serilog:WriteTo:Seq").Exists().Should().BeFalse();
    }

    /// <summary>Sobe o log com o sink <c>SeqOtlp</c> apontando para o Seq falso e a <paramref name="configuracao"/> do caso.</summary>
    private async Task RegistrarAsync(Dictionary<string, string?> configuracao)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = Environments.Production,
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Serilog:Using:0"] = "ControleFinanceiro.Observabilidade",
            ["Serilog:WriteTo:Seq:Name"] = "SeqOtlp",
            ["Serilog:WriteTo:Seq:Args:serviceName"] = "servico-teste",
            ["Serilog:WriteTo:Seq:Args:endpoint"] = _seq.UrlLogs,
        });
        builder.Configuration.AddInMemoryCollection(configuracao);

        builder.AddLogging();
        Log.Information("Evento");
        await Log.CloseAndFlushAsync();
    }
}
