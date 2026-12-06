using ControleFinanceiro.Agente;
using ControleFinanceiro.Agente.Cli;
using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Observabilidade;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Serilog;

// dotnet run --project src/ControleFinanceiro.Agente.Cli -- <ano> <mes>, a partir da raiz do repositório, de onde parte o
// caminho do servidor publicado no appsettings.Development.json.
if (args.Length != 2 || !int.TryParse(args[0], out int ano) || !int.TryParse(args[1], out int mes))
{
    await Console.Error.WriteLineAsync("Uso: ControleFinanceiro.Agente.Cli <ano> <mes>");
    return 2;
}

// Os argumentos não vão à configuração: são o ano e o mês, e não pares chave=valor.
HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    ContentRootPath = AppContext.BaseDirectory,
});

// Fora de Development, o host não carrega o appsettings.Development.json nem os User Secrets, onde fica a
// Anthropic:ApiKey, e o agente só roda na máquina de desenvolvimento. As variáveis de ambiente vêm depois para
// continuarem vencendo os dois.
builder.Configuration
    .AddJsonFile("appsettings.Development.json", optional: true)
    .AddUserSecrets<Program>(optional: true)
    .AddEnvironmentVariables();

// O stdout é das linhas JSON: o appsettings.json manda o log para o stderr e para um arquivo na pasta do host.
builder.AddLogging();

try
{
    builder.Services
        .AddAgente()
        .AddTransient<IDestinoSugestoes, DestinoSugestoesConsole>();

    using IHost host = builder.Build();
    using CancellationTokenSource cancelamento = new();
    Console.CancelKeyPress += (_, evento) =>
    {
        evento.Cancel = true;
        cancelamento.Cancel();
    };

    try
    {
        await host.StartAsync(cancelamento.Token);
    }
    catch (Exception excecao) when (FalhasConfiguracao(excecao).Length > 0)
    {
        foreach (string falha in FalhasConfiguracao(excecao))
            await Console.Error.WriteLineAsync(falha);

        return 1;
    }

    Result<RelatoConciliacao> relato = await host.Services
        .GetRequiredService<AgenteConciliacao>()
        .ConciliarAsync(ano, mes, cancelamento.Token);

    await host.StopAsync(CancellationToken.None);

    if (relato.IsFailure)
    {
        await Console.Error.WriteLineAsync(relato.Error);
        return 1;
    }

    await Console.Out.WriteLineAsync(SaidaConsole.Linha(relato.Value));
    return 0;
}
catch (Exception excecao)
{
    Log.Fatal(excecao, "O agente de conciliação terminou com uma exceção.");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

// Com mais de uma seção inválida, a partida junta as falhas num AggregateException.
static string[] FalhasConfiguracao(Exception excecao)
{
    IEnumerable<Exception> excecoes = excecao is AggregateException agregada ? agregada.InnerExceptions : [excecao];
    return excecoes
        .OfType<OptionsValidationException>()
        .SelectMany(validacao => validacao.Failures)
        .ToArray();
}
