using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.ListarPendencias;
using ControleFinanceiro.WebApi.Endpoints.Importacoes.ImportarFatura;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Importacoes;
using ControleFinanceiro.WebApi.Tests.Importacoes.ImportarFatura;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Beneficiarios.ListarPendencias;

[Collection(ApiCollection.Nome)]
public sealed class ListarPendenciasBeneficiarioEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public ListarPendenciasBeneficiarioEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Get_Quando_FaturaImportadaSemAliases_Deve_ListarCadaTextoComAsSaidas(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        ImportarFaturaResponse importada = await ImportarFaturaSemAliasesAsync(idUsuario);

        ListarPendenciasBeneficiarioResponse corpo = await ListarComSucessoAsync(idUsuario);

        // As seis saídas do arquivo, em cinco textos; o pagamento da fatura anterior e o estorno são entradas.
        corpo.Pendencias.Should().Equal(
            new ListarPendenciasBeneficiarioResponse.Pendencia("SERVICO INTERNACIONAL FICTICIO", QuantidadeTransacoes: 1, new DateOnly(2026, 03, 10)),
            new ListarPendenciasBeneficiarioResponse.Pendencia("APLICATIVO DE TRANSPORTE FICTICIO", QuantidadeTransacoes: 2, new DateOnly(2026, 03, 06)),
            new ListarPendenciasBeneficiarioResponse.Pendencia("MERCADO FICTICIO", QuantidadeTransacoes: 1, new DateOnly(2026, 03, 05)),
            new ListarPendenciasBeneficiarioResponse.Pendencia("PADARIA EXEMPLO", QuantidadeTransacoes: 1, new DateOnly(2026, 02, 28)),
            new ListarPendenciasBeneficiarioResponse.Pendencia("LOJA DE EXEMPLO", QuantidadeTransacoes: 1, new DateOnly(2025, 07, 15)));
        importada.BeneficiariosSemAlias.Should().Be(5);
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_AliasCadastradoComOTextoDaFila_Deve_TirarOTextoDaFila(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ImportarFaturaSemAliasesAsync(idUsuario);
        IReadOnlyList<ListarPendenciasBeneficiarioResponse.Pendencia> antes = (await ListarComSucessoAsync(idUsuario)).Pendencias;
        string texto = antes[0].Texto;
        await _api.CadastrarBeneficiariosAsync(idUsuario, new CadastrarLoteBeneficiariosRequest
        {
            Itens = [new ItemBeneficiarioDto { Alias = texto, Nome = texto }],
        });

        ListarPendenciasBeneficiarioResponse corpo = await ListarComSucessoAsync(idUsuario);

        corpo.Pendencias.Should().BeEquivalentTo(antes.Skip(1));
    }

    [Fact]
    public async Task Get_Quando_IdUsuarioVazio_Deve_RetornarErroNoIdUsuario()
    {
        using HttpResponseMessage resposta = await ListarAsync(Guid.Empty);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().Equal("idUsuario");
    }

    /// <summary>A fatura do C6 importada com os cartões e as categorias cadastrados, mas sem nenhum beneficiário.</summary>
    private async Task<ImportarFaturaResponse> ImportarFaturaSemAliasesAsync(Guid idUsuario)
    {
        LayoutArquivoImportacao layout = LayoutArquivoImportacao.C6CartaoCsv;
        await _api.ResolverCartoesDaFaturaAsync(idUsuario, layout, FaturaCartaoC6.Completo());
        await _api.ResolverCategoriasDaFaturaAsync(idUsuario, layout, FaturaCartaoC6.Completo());

        return await _api.ImportarFaturaComSucessoAsync(idUsuario, layout, FaturaCartaoC6.Completo());
    }

    private async Task<ListarPendenciasBeneficiarioResponse> ListarComSucessoAsync(Guid idUsuario)
    {
        using HttpResponseMessage resposta = await ListarAsync(idUsuario);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<ListarPendenciasBeneficiarioResponse>())!;
    }

    private Task<HttpResponseMessage> ListarAsync(Guid idUsuario) =>
        _api.Client.GetAsync(new Uri($"/api/usuarios/{idUsuario}/beneficiarios/pendencias", UriKind.Relative));
}
