using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ControleFinanceiro.WebApi.Tests.Infraestrutura;

[Collection(ApiCollection.Nome)]
public sealed class BancoDeDadosTests
{
    private readonly ApiComPostgresFixture _api;

    public BancoDeDadosTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    [Fact]
    public async Task Conexao_Quando_ApiSobe_Deve_SerADoContainer()
    {
        string? conexaoDaApi = await _api.ConsultarAsync(db => Task.FromResult(db.Database.GetConnectionString()));

        ApiComPostgresFixture.MesmoBanco(conexaoDaApi, _api.ConexaoDoContainer).Should().BeTrue(
            "os testes nunca podem gravar no banco local, que tem dados reais");
    }

    [Fact]
    public async Task HealthChecks_Quando_ApiSobe_Deve_EstarSaudaveis()
    {
        HealthCheckService healthChecks = _api.ServiceProvider.GetRequiredService<HealthCheckService>();

        HealthReport relatorio = await healthChecks.CheckHealthAsync();

        relatorio.Status.Should().Be(HealthStatus.Healthy);
    }

    [Fact]
    public void Servicos_Quando_ScopedResolvidoDaRaiz_Deve_Falhar()
    {
        Action resolver = () => _api.ServiceProvider.GetRequiredService<ControleFinanceiroDbContext>();

        resolver.Should().ThrowExactly<InvalidOperationException>(
            "fora de Development, a fixture liga a validação de escopos que o host só liga sozinho em Development");
    }
}
