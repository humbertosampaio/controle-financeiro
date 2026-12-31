using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.WebApi.Autenticacao;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;

namespace ControleFinanceiro.WebApi.Tests.Autenticacao;

/// <summary>Testes de unidade, sem API nem banco: o adaptador lê o usuário da rota ou da claim da requisição corrente.</summary>
public sealed class UsuarioAtualAutenticadoTests
{
    [Theory, DomainAutoData]
    public void Id_Quando_Claim_Deve_RetornarOId(IdUsuario esperado)
    {
        UsuarioAtualAutenticado sut = CriarComClaim(esperado.Value.ToString());

        IdUsuario result = sut.Id;

        result.Should().Be(esperado);
    }

    [Theory, DomainAutoData]
    public void Id_Quando_RotaEClaim_Deve_RetornarOIdDaRota(IdUsuario idRota, IdUsuario idClaim)
    {
        DefaultHttpContext httpContext = CriarContextoComClaim(idClaim.Value.ToString());
        httpContext.Request.RouteValues[UsuarioAtualAutenticado.ParametroRota] = idRota.Value.ToString();
        UsuarioAtualAutenticado sut = Criar(httpContext);

        IdUsuario result = sut.Id;

        result.Should().Be(idRota);
    }

    [Fact]
    public void Id_Quando_SemHttpContext_Deve_LancarExcecao()
    {
        UsuarioAtualAutenticado sut = new(new HttpContextAccessor());

        Func<IdUsuario> ler = () => sut.Id;

        ler.Should().ThrowExactly<InvalidOperationException>();
    }

    [Fact]
    public void Id_Quando_SemRotaNemClaim_Deve_LancarExcecao()
    {
        UsuarioAtualAutenticado sut = Criar(new DefaultHttpContext());

        Func<IdUsuario> ler = () => sut.Id;

        ler.Should().ThrowExactly<InvalidOperationException>();
    }

    [Theory]
    [InlineData("nao-e-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void Id_Quando_ClaimMalformada_Deve_LancarExcecao(string valorClaim)
    {
        UsuarioAtualAutenticado sut = CriarComClaim(valorClaim);

        Func<IdUsuario> ler = () => sut.Id;

        ler.Should().ThrowExactly<InvalidOperationException>();
    }

    private static UsuarioAtualAutenticado CriarComClaim(string valorClaim) => Criar(CriarContextoComClaim(valorClaim));

    private static UsuarioAtualAutenticado Criar(HttpContext httpContext) =>
        new(new HttpContextAccessor { HttpContext = httpContext });

    private static DefaultHttpContext CriarContextoComClaim(string valorClaim)
    {
        ClaimsIdentity identidade = new([new Claim(UsuarioAtualAutenticado.ClaimIdUsuario, valorClaim)]);
        return new DefaultHttpContext { User = new ClaimsPrincipal(identidade) };
    }
}
