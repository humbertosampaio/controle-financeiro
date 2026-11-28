using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Worker.Autenticacao;

/// <summary>
/// O usuário do evento em tratamento. Scoped, porque guarda o estado da mensagem: cada mensagem tem o seu escopo de DI, e o
/// <see cref="Eventos.EventDispatcher"/> o define antes de resolver os tratadores.
/// </summary>
internal sealed class UsuarioAtualEvento : IUsuarioAtual
{
    private IdUsuario? _id;

    /// <exception cref="InvalidOperationException">O usuário ainda não foi definido neste escopo.</exception>
    public IdUsuario Id => _id ?? throw new InvalidOperationException("O usuário do evento ainda não foi definido.");

    /// <exception cref="InvalidOperationException">O usuário já foi definido neste escopo.</exception>
    public void Definir(IdUsuario idUsuario)
    {
        if (_id is not null)
            throw new InvalidOperationException("O usuário do evento já foi definido neste escopo.");

        _id = idUsuario;
    }
}
