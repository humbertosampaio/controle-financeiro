using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Empresas;

/// <summary>O usuário já tem uma empresa com a mesma raiz de CNPJ, comum à matriz e às filiais.</summary>
public sealed class ErroEmpresaJaCadastrada : Erro
{
    public static readonly ErroEmpresaJaCadastrada Instancia = new();

    internal ErroEmpresaJaCadastrada()
        : base(
            "Empresas.JaCadastrada",
            "O usuário já tem uma empresa com esse CNPJ ou com o de outro estabelecimento dela.")
    {
    }
}
