using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Empresas;

/// <summary>Um dos aliases já é de outra empresa do usuário, a <see cref="IdEmpresa"/>.</summary>
public sealed class ErroAliasEmpresaJaAtribuido : Erro
{
    public IdEmpresa IdEmpresa { get; }

    internal ErroAliasEmpresaJaAtribuido(IdEmpresa idEmpresa)
        : base("Empresas.AliasJaAtribuido", "Um dos aliases já é de outra empresa do usuário.")
    {
        IdEmpresa = idEmpresa;
    }
}
