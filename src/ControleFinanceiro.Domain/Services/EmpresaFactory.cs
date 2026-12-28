using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Cria e altera a empresa do usuário, conferindo os aliases contra o nome dele; as regras entre as empresas são da
/// <see cref="EmpresasUsuario"/>.
/// </summary>
public static class EmpresaFactory
{
    /// <summary>
    /// A empresa nova, que entra na coleção. Falha com <see cref="ErroAliasNaoIdentificaEmpresa"/>,
    /// <see cref="ErroEmpresaJaCadastrada"/> ou <see cref="ErroAliasEmpresaJaAtribuido"/>.
    /// </summary>
    /// <param name="aliases">Ao menos um.</param>
    /// <exception cref="ArgumentException">
    /// Quando as empresas são de outro usuário ou não há alias: é bug de quem chama.
    /// </exception>
    public static Result<Empresa, Erro> Criar(
        Usuario usuario,
        EmpresasUsuario empresasUsuario,
        Cnpj cnpj,
        TextoObrigatorio razaoSocial,
        IReadOnlyCollection<AliasEmpresa> aliases)
    {
        empresasUsuario.ConferirDono(usuario.Id, nameof(empresasUsuario));

        return ConferirAliases(usuario, aliases)
            .Bind(() => empresasUsuario.Criar(cnpj, razaoSocial, aliases));
    }

    /// <summary>Substitui o CNPJ, a razão social e os aliases da empresa, com as mesmas falhas do <see cref="Criar"/>.</summary>
    /// <param name="aliases">Ao menos um.</param>
    /// <exception cref="ArgumentException">
    /// Quando as empresas são de outro usuário, a empresa não está entre elas ou não há alias: é bug de quem chama.
    /// </exception>
    public static UnitResult<Erro> Alterar(
        Usuario usuario,
        EmpresasUsuario empresasUsuario,
        Empresa empresa,
        Cnpj cnpj,
        TextoObrigatorio razaoSocial,
        IReadOnlyCollection<AliasEmpresa> aliases)
    {
        empresasUsuario.ConferirDono(usuario.Id, nameof(empresasUsuario));

        return ConferirAliases(usuario, aliases)
            .Bind(() => empresasUsuario.Alterar(empresa, cnpj, razaoSocial, aliases));
    }

    private static UnitResult<Erro> ConferirAliases(Usuario usuario, IReadOnlyCollection<AliasEmpresa> aliases)
    {
        return UnitResult.FailureIf<Erro>(
            aliases.Any(alias => usuario.NomeContem((TextoNormalizado)alias.TextoNormalizado)),
            ErroAliasNaoIdentificaEmpresa.Instancia);
    }
}
