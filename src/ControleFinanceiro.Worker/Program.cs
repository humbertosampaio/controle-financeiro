using ControleFinanceiro.Application;
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.Worker;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();
builder.Services
    .AddApplication()
    .AddInfrastructurePersistence(builder.Configuration)
    .AddWorker(builder.Configuration);

await builder.Build().RunAsync();
