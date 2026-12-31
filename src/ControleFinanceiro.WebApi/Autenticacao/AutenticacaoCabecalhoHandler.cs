using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using System.Security.Claims;
using System.Text.Encodings.Web;

namespace ControleFinanceiro.WebApi.Autenticacao;

/// <summary>
/// Autentica a requisição pelo id do usuário no header <see cref="Cabecalho"/>, conferindo no banco se ele existe, e emite
/// a claim <see cref="UsuarioAtualAutenticado.ClaimIdUsuario"/>.
/// </summary>
/// <remarks>
/// É provisório e não prova a identidade: quem alcança a API e conhece um id age como aquele usuário. Só serve com a API
/// em localhost. O esquema que o substituir também precisa garantir que o usuário existe, porque os endpoints contam com
/// isso.
/// </remarks>
public sealed class AutenticacaoCabecalhoHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string Esquema = "Cabecalho";
    public const string Cabecalho = "Id-Usuario";

    private readonly IUsuarioRepository _usuarioRepository;

    public AutenticacaoCabecalhoHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IUsuarioRepository usuarioRepository)
        : base(options, logger, encoder)
    {
        _usuarioRepository = usuarioRepository;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(Cabecalho, out StringValues valor))
            return AuthenticateResult.NoResult();

        // As mensagens não repetem o valor recebido.
        if (!IdUsuario.TryParse(valor, provider: null, out IdUsuario idUsuario))
            return AuthenticateResult.Fail($"O header {Cabecalho} não traz um id de usuário válido.");

        Maybe<Usuario> usuario = await _usuarioRepository.ObterPorIdAsync(idUsuario, Context.RequestAborted);
        if (usuario.HasNoValue)
            return AuthenticateResult.Fail($"O usuário do header {Cabecalho} não existe.");

        ClaimsIdentity identidade = new([new Claim(UsuarioAtualAutenticado.ClaimIdUsuario, idUsuario.ToString())], Esquema);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identidade), Esquema));
    }
}
