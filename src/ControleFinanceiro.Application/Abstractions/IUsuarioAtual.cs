using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Application.Abstractions;

/// <summary>
/// O usuário de quem faz a requisição. Cada host com acesso ao banco (a API, o servidor MCP, o worker) registra o seu adaptador; o agente usa o usuário do servidor MCP.
/// </summary>
public interface IUsuarioAtual
{
    /// <exception cref="InvalidOperationException">Não há usuário no contexto da execução.</exception>
    IdUsuario Id { get; }
}
