extern alias webapi;

using ControleFinanceiro.WebApi.Endpoints.Despesas;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ControleFinanceiro.WebApi.Tests.Despesas;

[Collection(ApiCollection.Nome)]
public sealed class DespesasRecorrentesOptionsTests
{
    public const string ChaveMargemValorPadrao =
        $"{DespesasRecorrentesOptions.Secao}:{nameof(DespesasRecorrentesOptions.MargemValorPadrao)}";

    private readonly ApiComPostgresFixture _api;

    public DespesasRecorrentesOptionsTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    /// <summary>O padrão que a API publicada usa: a dos outros testes troca a margem pela dela.</summary>
    [Fact]
    public async Task Appsettings_Deve_TrazerAMargemPadraoDe20PorCento()
    {
        await using WebApplicationFactory<webapi::Program> api = _api.CriarApi();
        string pasta = api.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;

        IConfiguration appsettings = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(pasta, "appsettings.json"), optional: false)
            .Build();

        appsettings.GetValue<decimal?>(ChaveMargemValorPadrao).Should().Be(20m);
    }

    /// <summary>A partida da API barra a margem padrão inválida, com a chave da configuração na falha.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("101")]
    public async Task CriarApi_Quando_MargemPadraoAusenteOuInvalida_Deve_ImpedirAPartida(string margem)
    {
        await using WebApplicationFactory<webapi::Program> api = _api
            .CriarApi()
            .WithWebHostBuilder(builder => builder.UseSetting(ChaveMargemValorPadrao, margem));

        Action partida = () => api.CreateClient();

        partida.Should().ThrowExactly<OptionsValidationException>()
            .Which.Failures.Should().ContainSingle(falha => falha.StartsWith(ChaveMargemValorPadrao, StringComparison.OrdinalIgnoreCase));
    }
}
