using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Empresas;

/// <summary>
/// Um dos aliases não distingue a empresa: só tem palavras do nome do usuário, e faria das transferências próprias
/// um aporte.
/// </summary>
public sealed class ErroAliasNaoIdentificaEmpresa : Erro
{
    public static readonly ErroAliasNaoIdentificaEmpresa Instancia = new();

    internal ErroAliasNaoIdentificaEmpresa()
        : base(
            "Empresas.AliasNaoIdentifica",
            "Cada alias precisa ter uma palavra que não esteja no nome do usuário.")
    {
    }
}
