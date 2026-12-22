using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Worker.Autenticacao;

/// <summary>
/// O usuário do escopo de DI em andamento. Scoped, porque guarda o estado do escopo: quem abre o escopo define o usuário
/// antes de resolver os serviços que o leem. São o <see cref="Eventos.EventDispatcher"/>, uma vez por mensagem do outbox, e o
/// <see cref="OpenFinance.SincronizacaoDiariaWorker"/>, uma vez por sincronização.
/// </summary>
internal sealed class UsuarioAtualEscopo : IUsuarioAtual
{
    private IdUsuario? _id;

    /// <exception cref="InvalidOperationException">O usuário ainda não foi definido neste escopo.</exception>
    public IdUsuario Id => _id ?? throw new InvalidOperationException("O usuário do escopo ainda não foi definido.");

    /// <exception cref="InvalidOperationException">O usuário já foi definido neste escopo.</exception>
    public void Definir(IdUsuario idUsuario)
    {
        if (_id is not null)
            throw new InvalidOperationException("O usuário do escopo já foi definido neste escopo.");

        _id = idUsuario;
    }
}
