using ControleFinanceiro.Application;
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.Infrastructure.Pluggy;
using ControleFinanceiro.Worker;
using Serilog;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();

try
{
    builder.Services
        .AddApplication()
        .AddInfrastructurePersistence(builder.Configuration)
        .AddInfrastructurePluggy()
        .AddWorker();

    await builder.Build().RunAsync();
}
catch (Exception excecao)
{
    Log.Fatal(excecao, "O worker terminou com uma exceção.");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}
