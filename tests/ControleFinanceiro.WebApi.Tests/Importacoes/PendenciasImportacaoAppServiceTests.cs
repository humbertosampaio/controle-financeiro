using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;

namespace ControleFinanceiro.WebApi.Tests.Importacoes;

/// <summary>
/// As pendências da fatura e do extrato pelo <see cref="PendenciasImportacaoAppService"/>, pela ponte <see cref="ImportacaoExtensions"/>,
/// com o que já foi resolvido cadastrado pela API.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class PendenciasImportacaoAppServiceTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public PendenciasImportacaoAppServiceTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // O usuário resolveu o cartão físico e os textos dos lançamentos dele, e outro usuário, os do virtual: ficam
    // pendentes, para o usuário, o final virtual e os textos e as categorias das linhas dele.
    [Theory, ApiAutoData]
    public async Task ListarDaFatura_Quando_ParteResolvidaApenasPorOutroUsuario_Deve_ListarOQueFaltaAoUsuario(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest cadastroOutroUsuario,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idOutroUsuario = await _api.CadastrarUsuarioAsync(cadastroOutroUsuario);
        await _api.ResolverPendenciasFaturaAsync(idUsuario, fatura.ApenasLancamentosFinal(fatura.SufixoFisico));
        await _api.ResolverPendenciasFaturaAsync(idOutroUsuario, fatura.ApenasLancamentosFinal(fatura.SufixoVirtual));

        PendenciasFaturaDto pendencias = await _api.ListarPendenciasFaturaAsync(idUsuario, fatura.Completa());

        pendencias.Finais.Where(f => f.Cartao.HasNoValue).Select(f => f.Sufixo).Should().Equal(fatura.SufixoVirtual);
        pendencias.Beneficiarios.Should().Equal(
            fatura.CompraAVistaVirtual.AliasTextoBeneficiario!,
            fatura.CompraRepetida.AliasTextoBeneficiario!);
        pendencias.CategoriasBanco.Should().Equal(
            fatura.CompraAVistaVirtual.AliasCategoriaBanco!,
            fatura.Estorno.AliasCategoriaBanco!,
            fatura.CompraRepetida.AliasCategoriaBanco!);
    }

    [Theory, ApiAutoData]
    public async Task ListarDoExtrato_Quando_NadaResolvido_Deve_ListarAContaEOsTextosDasSaidas(CadastrarUsuarioRequest cadastro, ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        PendenciasExtratoDto pendencias = await _api.ListarPendenciasExtratoAsync(idUsuario, extrato.Completo());

        pendencias.Conta.Should().HaveNoValue();
        pendencias.Beneficiarios.Should().Equal(
            extrato.Saida.AliasTextoBeneficiario!,
            extrato.OutraSaida.AliasTextoBeneficiario!,
            extrato.TarifaRepetida.AliasTextoBeneficiario!);
    }
}
