using ControleFinanceiro.Application;
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.Worker;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();
builder.Services
    .AddApplication()
    .AddInfrastructurePersistence(builder.Configuration)
    .AddWorker();

await builder.Build().RunAsync();
