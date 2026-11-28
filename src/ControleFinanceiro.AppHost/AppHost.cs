using ControleFinanceiro.AppHost.Resources;

IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder(args);

ControleFinanceiroDatabase controleFinanceiroDatabase = new(builder);

IResourceBuilder<ProjectResource> webApi = builder.AddProject<Projects.ControleFinanceiro_WebApi>("controlefinanceiro-webapi")
    .WithReference(controleFinanceiroDatabase.Resource)
    .WaitFor(controleFinanceiroDatabase.Resource)
    .WithHttpHealthCheck("/health");

// A API aplica as migrations em Development: o worker só sobe com ela saudável.
builder.AddProject<Projects.ControleFinanceiro_Worker>("controlefinanceiro-worker")
    .WithReference(controleFinanceiroDatabase.Resource)
    .WaitFor(webApi);

await builder.Build().RunAsync();
