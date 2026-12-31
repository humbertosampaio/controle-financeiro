using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Usuarios;
using System.Security.Claims;

namespace ControleFinanceiro.WebApi.Autenticacao;

/// <summary>
/// Tira o usuário atual do <c>{idUsuario}</c> da rota, se ela o tiver, e senão da claim <see cref="ClaimIdUsuario"/>, que
/// a autenticação emite. A leitura da rota é provisória: atende os endpoints que ainda não migraram para o header.
/// </summary>
public sealed class UsuarioAtualAutenticado : IUsuarioAtual
{
    public const string ParametroRota = "idUsuario";

    /// <summary>
    /// O id do usuário no domínio. É uma claim própria, e não a <see cref="ClaimTypes.NameIdentifier"/>, que identifica a
    /// conta de quem se autentica.
    /// </summary>
    public const string ClaimIdUsuario = "id_usuario";

    private readonly IHttpContextAccessor _httpContextAccessor;

    public UsuarioAtualAutenticado(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    /// <exception cref="InvalidOperationException">
    /// Quando não há requisição, ou ela não traz um usuário válido: o endpoint que chega aqui exige autenticação.
    /// </exception>
    public IdUsuario Id
    {
        get
        {
            HttpContext httpContext = _httpContextAccessor.HttpContext
                ?? throw new InvalidOperationException("Não há requisição em andamento para saber o usuário atual.");

            string? valor = httpContext.Request.RouteValues.TryGetValue(ParametroRota, out object? valorRota)
                ? valorRota?.ToString()
                : httpContext.User.FindFirstValue(ClaimIdUsuario);

            if (!IdUsuario.TryParse(valor, provider: null, out IdUsuario idUsuario))
                throw new InvalidOperationException("A requisição não traz um usuário válido.");

            return idUsuario;
        }
    }
}
