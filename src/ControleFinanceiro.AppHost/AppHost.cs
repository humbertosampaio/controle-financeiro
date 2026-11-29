using Aspire.Hosting.Dotnet;
using ControleFinanceiro.AppHost.Resources;

IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder(args);

ControleFinanceiroDatabase controleFinanceiroDatabase = new(builder);

IResourceBuilder<DotnetProjectResource> webApi = builder.AddDotnetProject(
    "controlefinanceiro-webapi",
    "../ControleFinanceiro.WebApi/ControleFinanceiro.WebApi.csproj")
    .WithReference(controleFinanceiroDatabase.Resource)
    .WaitFor(controleFinanceiroDatabase.Resource)
    .WithHttpHealthCheck("/health");

// A API aplica as migrations em Development: o worker só sobe com ela saudável.
builder.AddDotnetProject(
    "controlefinanceiro-worker",
    "../ControleFinanceiro.Worker/ControleFinanceiro.Worker.csproj")
    .WithReference(controleFinanceiroDatabase.Resource)
    .WaitFor(webApi);

await builder.Build().RunAsync();
