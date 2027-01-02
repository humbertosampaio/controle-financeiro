using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using FastEndpoints;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;

namespace ControleFinanceiro.WebApi.Tests.Autenticacao;

/// <summary>
/// Confere a convenção na API composta pelo <c>Program.cs</c>: todo endpoint exige o usuário autenticado, menos o cadastro
/// do usuário, e nenhum recebe o usuário na rota. O 401 em si é conferido no <see cref="AutenticacaoCabecalhoTests"/>.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class AutenticacaoEndpointsTests
{
    private readonly ApiComPostgresFixture _api;

    public AutenticacaoEndpointsTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    [Fact]
    public void Configure_Deve_ExigirAutenticacaoEmTodoEndpointMenosNoCadastroUsuario()
    {
        IEnumerable<Type> endpointsAnonimos = EndpointsDaApi()
            .Where(e => !ExigeAutenticacao(e))
            .Select(e => e.Metadata.GetMetadata<EndpointDefinition>()!.EndpointType);

        endpointsAnonimos.Should().Equal(typeof(CadastrarUsuarioEndpoint));
    }

    [Fact]
    public void Configure_Deve_DeixarOUsuarioForaDaRota()
    {
        IEnumerable<string?> rotasComUsuario = EndpointsDaApi()
            .Where(e => e.RoutePattern.GetParameter("idUsuario") is not null)
            .Select(e => e.RoutePattern.RawText);

        rotasComUsuario.Should().BeEmpty();
    }

    private IEnumerable<RouteEndpoint> EndpointsDaApi()
    {
        return _api.ObterServicos<EndpointDataSource>()
            .SelectMany(fonte => fonte.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<EndpointDefinition>() is not null);
    }

    private static bool ExigeAutenticacao(RouteEndpoint endpoint)
    {
        return endpoint.Metadata.GetMetadata<IAuthorizeData>() is not null
            && endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null;
    }
}
