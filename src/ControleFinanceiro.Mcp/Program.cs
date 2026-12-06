using ControleFinanceiro.Application;
using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Infrastructure.Importacao;
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.Mcp;
using ControleFinanceiro.Observabilidade;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;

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
    // A pasta dados/ do repositório, de onde a cópia publicada em artifacts/mcp/ sobe duas pastas. Fora dela, como no bin
    // do src ou dos testes, a pasta padrão não existe e a importação falha fechado: nunca se procura o repositório subindo
    // pastas, porque nos testes isso acharia os dados reais.
    string origemImportacao = builder.Configuration["Mcp:OrigemArquivoImportacao"]
        ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "dados"));

    // Só o agente liga o modo de avaliação, pela variável de ambiente do processo que ele inicia.
    bool reabrirConciliacao = builder.Configuration.GetValue<bool>(ModoAvaliacao.Chave);

    builder.Services
        .AddApplication(reabrirConciliacao)
        .AddInfrastructurePersistence(builder.Configuration)
        .AddInfrastructureImportacao()
        .AddOrigemArquivoImportacao(origemImportacao)
        .AddMcp(reabrirConciliacao);

    await builder.Build().RunAsync();
}
catch (Exception excecao)
{
    Log.Fatal(excecao, "O servidor MCP terminou com uma exceção.");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}
