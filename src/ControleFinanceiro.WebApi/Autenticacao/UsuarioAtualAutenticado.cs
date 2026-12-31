using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Usuarios;
using System.Security.Claims;

namespace ControleFinanceiro.WebApi.Autenticacao;

/// <summary>Tira o usuário atual da claim <see cref="ClaimIdUsuario"/>, que a autenticação emite.</summary>
public sealed class UsuarioAtualAutenticado : IUsuarioAtual
{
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

            string? valor = httpContext.User.FindFirstValue(ClaimIdUsuario);

            if (!IdUsuario.TryParse(valor, provider: null, out IdUsuario idUsuario))
                throw new InvalidOperationException("A requisição não traz um usuário válido.");

            return idUsuario;
        }
    }
}
