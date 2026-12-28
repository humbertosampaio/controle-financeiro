using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Empresas;

/// <summary>
/// Um dos aliases não distingue a empresa: só traz o nome do usuário, mesmo escrito junto, e faria das transferências
/// próprias um aporte.
/// </summary>
public sealed class ErroAliasNaoIdentificaEmpresa : Erro
{
    public static readonly ErroAliasNaoIdentificaEmpresa Instancia = new();

    internal ErroAliasNaoIdentificaEmpresa()
        : base(
            "Empresas.AliasNaoIdentifica",
            "Cada alias precisa ter algo além do nome do usuário.")
    {
    }
}
