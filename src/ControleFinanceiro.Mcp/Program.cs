using ControleFinanceiro.Application;
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.Infrastructure.Pluggy;
using ControleFinanceiro.Mcp;
using ControleFinanceiro.Observabilidade;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

// O diretório de trabalho é o que o cliente MCP escolher: a raiz do conteúdo não pode depender dele.
HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});

// O cliente MCP inicia o processo fora de Development, onde o host não carrega o appsettings.Development.json nem os
// User Secrets, e o servidor só roda na máquina de desenvolvimento. As variáveis de ambiente vêm depois para
// continuarem vencendo os dois.
builder.Configuration
    .AddJsonFile("appsettings.Development.json", optional: true)
    .AddUserSecrets<Program>(optional: true)
    .AddEnvironmentVariables();

// Sem logger ainda, a configuração inválida do log sai no stderr, que o cliente MCP mostra, e o servidor não sobe.
IReadOnlyList<string> falhasLog = ConfiguracaoLog.Falhas(builder.Configuration);
if (falhasLog.Count > 0)
{
    foreach (string falha in falhasLog)
        await Console.Error.WriteLineAsync(falha);

    Environment.ExitCode = 1;
    return;
}

// O stdout é do protocolo: o appsettings.json manda o log para o stderr e para um arquivo na pasta do servidor.
builder.AddLogging();

try
{
    // A lista de ferramentas é fixada no registro, antes de haver o IServiceProvider: as flags são avaliadas aqui, da configuração.
    bool modoAvaliacao = await Features.IsEnabledAsync(builder.Configuration, Features.ModoAvaliacao);
    bool vinculoAutomatico = await Features.IsEnabledAsync(builder.Configuration, Features.VinculoAutomatico);

    builder.Services
        .AddApplication()
        .AddInfrastructurePersistence(builder.Configuration)
        .AddInfrastructurePluggy()
        .AddMcp(modoAvaliacao, vinculoAutomatico);

    await builder.Build().RunAsync();
}
catch (Exception excecao)
{
    builder.RegistrarFalhaFatal(excecao, "O servidor MCP terminou com uma exceção.");
    throw;
}
finally
{
    await builder.FecharLogAsync();
}
