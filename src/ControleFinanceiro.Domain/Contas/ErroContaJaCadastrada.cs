using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Contas;

/// <summary>O usuário já tem uma conta do mesmo banco com o mesmo final, de qualquer tipo.</summary>
public sealed class ErroContaJaCadastrada : Erro
{
    internal ErroContaJaCadastrada(Banco banco, SufixoConta sufixo)
        : base("Contas.JaCadastrada", $"O usuário já tem uma conta {banco.Name} com final {sufixo}.")
    {
    }
}
