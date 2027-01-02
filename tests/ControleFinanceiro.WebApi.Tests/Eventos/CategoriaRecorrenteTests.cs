using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Despesas;
using ControleFinanceiro.Tests.Shared.Api.Despesas.VincularTransacao;
using ControleFinanceiro.Tests.Shared.Api.Eventos;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Categorias.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Despesas.AlterarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Eventos;

/// <summary>
/// As despesas gravadas da recorrente quando o worker trata a mensagem da categoria que o usuário trocou nela.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class CategoriaRecorrenteTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public CategoriaRecorrenteTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    /// <remarks>A segunda troca é gravada antes de a primeira ser tratada: as duas mensagens levam a categoria atual.</remarks>
    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_CategoriaTrocadaDuasVezes_Deve_LevarAUltimaApenasAsDespesasDaRecorrente(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarLoteCategoriasRequest categorias,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Guid idRecorrente = await _api.CadastrarRecorrenteDaCompraAsync(idUsuario, compra, recorrente, valor: compra.ValorVigente);
        await _api.ProcessarOutboxAsync();
        (await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista)).IdDespesaRecorrente.Should().Be(IdDespesaRecorrente.From(idRecorrente));
        await _api.GravarPrevistaAsync(await _api.PreverAdiadaAsync(idRecorrente, fatura.MesVencimento.Posterior()));
        List<Despesa> despesasAntes = await _api.ObterTodosAsync(db => db.Despesas);
        IReadOnlyList<Guid> idsCategorias = await _api.CadastrarCategoriasAsync(idUsuario, categorias);
        Guid idUltimaCategoria = idsCategorias[1];

        await TrocarCategoriaAsync(idUsuario, idRecorrente, idsCategorias[0]);
        await TrocarCategoriaAsync(idUsuario, idRecorrente, idUltimaCategoria);
        await _api.ProcessarOutboxAsync();

        List<Despesa> despesas = await _api.ObterTodosAsync(db => db.Despesas);
        IdDespesaRecorrente idDespesaRecorrente = IdDespesaRecorrente.From(idRecorrente);
        despesas.Where(d => d.IdDespesaRecorrente == idDespesaRecorrente)
            .Should().HaveCount(2)
            .And.OnlyContain(d => d.IdCategoria == IdCategoriaDespesa.From(idUltimaCategoria));
        despesas.Where(d => d.IdDespesaRecorrente is null).Select(d => (d.Id, d.IdCategoria))
            .Should().NotBeEmpty()
            .And.BeEquivalentTo(despesasAntes.Where(d => d.IdDespesaRecorrente is null).Select(d => (d.Id, d.IdCategoria)));
    }

    private async Task TrocarCategoriaAsync(Guid idUsuario, Guid idRecorrente, Guid idCategoria)
    {
        using HttpResponseMessage resposta = await _api.AlterarRecorrenteAsync(
            idUsuario,
            idRecorrente,
            new AlterarDespesaRecorrenteRequest { IdCategoria = idCategoria });
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
}
