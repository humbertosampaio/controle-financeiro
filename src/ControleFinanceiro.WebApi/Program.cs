using ControleFinanceiro.Application;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.Infrastructure.Pluggy;
using ControleFinanceiro.Observabilidade;
using ControleFinanceiro.WebApi;
using ControleFinanceiro.WebApi.Autenticacao;
using CSharpFunctionalExtensions;
using FastEndpoints;
using FastEndpoints.Swagger;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

Result.Configuration.ErrorMessagesSeparator = "\n";
ValidatorOptions.Global.LanguageManager.Culture = AppDefaults.CulturaPtBr;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
// Só a API rastreia o banco: no worker, a consulta ao outbox a cada volta do laço viraria um trace raiz.
builder.Services.AddOpenTelemetry().WithTracing(tracing => tracing.AddConsultasBanco());

try
{
    builder.Services
        .AddApplication()
        .AddInfrastructurePersistence(builder.Configuration)
        .AddInfrastructurePluggy()
        .AddWebApi();

    WebApplication app = builder.Build();

    if (app.Environment.IsDevelopment())
    {
        await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
        {
            ControleFinanceiroDbContext dbContext = scope.ServiceProvider.GetRequiredService<ControleFinanceiroDbContext>();
            await dbContext.Database.MigrateAsync();
        }
    }

    // A ordem é explícita: na automática, a autenticação viria antes do redirecionamento para HTTPS.
    app.UseHttpsRedirection();
    app.UseAuthentication();
    app.UseAuthorization();

    app.MapDefaultEndpoints()
        .UseFastEndpoints(c =>
        {
            c.Endpoints.RoutePrefix = "api";
            // O Configurator é um delegate só: outra configuração global de endpoint se compõe aqui dentro.
            c.Endpoints.Configurator = UsuarioRotaPreProcessor.Aplicar;
            c.Errors.UseProblemDetails();
        });

    if (app.Environment.IsDevelopment())
        app.UseSwaggerGen();

    await app.RunAsync();
}
// O WebApplicationFactory dos testes interrompe a partida com o HostAbortedException depois de montar o host.
catch (Exception excecao) when (excecao is not HostAbortedException)
{
    builder.RegistrarFalhaFatal(excecao, "A API terminou com uma exceção.");
    throw;
}
finally
{
    await builder.FecharLogAsync();
}
