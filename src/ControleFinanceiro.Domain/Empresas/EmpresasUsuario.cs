using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Empresas;

/// <summary>
/// Todas as empresas de um usuário, e só as dele: o lugar das regras entre as empresas, uma por raiz de CNPJ e cada alias
/// em uma só, e da escolha entre as que um texto menciona.
/// </summary>
public sealed class EmpresasUsuario : ColecaoUsuario<Empresa, IdEmpresa>
{
    /// <summary>Confere que as empresas são do usuário.</summary>
    /// <remarks>
    /// Aceita a raiz de CNPJ e o alias repetidos, que duas requisições ao mesmo tempo podem gravar: recusá-los aqui impediria
    /// até a alteração que conserta o cadastro. O <see cref="Criar"/> e o <see cref="Alterar"/> os recusam.
    /// </remarks>
    /// <param name="empresas">Todas as empresas do usuário, na ordem do cadastro, que desempata a <see cref="ObterMencionadaEm"/>.</param>
    /// <exception cref="ArgumentException">Quando uma empresa é de outro usuário: é bug de quem chama.</exception>
    public EmpresasUsuario(IdUsuario idUsuario, IEnumerable<Empresa> empresas)
        : base(idUsuario, empresas, nameof(empresas))
    {
    }

    /// <summary>
    /// A empresa cujo alias o texto traz; vazio quando ele não traz nenhum. Com mais de uma, vence a do alias que o
    /// <see cref="AliasEmpresa.ObterMencionadoEm"/> escolhe e, no empate, a cadastrada primeiro.
    /// </summary>
    public Maybe<Empresa> ObterMencionadaEm(TextoNormalizado texto)
    {
        return AliasEmpresa
            .ObterMencionadoEm(texto, Itens.SelectMany(e => e.Aliases))
            .Bind(alias => Itens.TryFirst(e => e.PossuiAlias(alias)));
    }

    /// <summary>A empresa que o usuário cadastra, que entra na coleção.</summary>
    /// <remarks>
    /// Interno pois a coleção não conhece o nome do usuário, que só o <see cref="Services.EmpresaFactory"/> confere.
    /// </remarks>
    internal Result<Empresa, Erro> Criar(Cnpj cnpj, TextoObrigatorio razaoSocial, IReadOnlyCollection<AliasEmpresa> aliases)
    {
        return Conferir(Itens, cnpj, aliases)
            .Map(() => Empresa.Criar(IdUsuario, cnpj, razaoSocial, aliases))
            .Tap(Adicionar);
    }

    /// <summary>Substitui o CNPJ, a razão social e os aliases da empresa, que não conflita com ela mesma.</summary>
    /// <remarks>Interno pelo mesmo motivo do <see cref="Criar"/>.</remarks>
    /// <exception cref="ArgumentException">Quando a empresa não está na coleção.</exception>
    internal UnitResult<Erro> Alterar(Empresa empresa, Cnpj cnpj, TextoObrigatorio razaoSocial, IReadOnlyCollection<AliasEmpresa> aliases)
    {
        ConferirPresenca(empresa, nameof(empresa));

        return Conferir(Itens.Where(e => e != empresa).ToArray(), cnpj, aliases)
            .Tap(() => empresa.Alterar(cnpj, razaoSocial, aliases));
    }

    /// <summary>Confere que nenhuma das empresas é do CNPJ nem tem um dos aliases.</summary>
    private static UnitResult<Erro> Conferir(IReadOnlyCollection<Empresa> empresas, Cnpj cnpj, IReadOnlyCollection<AliasEmpresa> aliases)
    {
        if (empresas.Any(e => e.EhDoCnpj(cnpj)))
            return ErroEmpresaJaCadastrada.Instancia;

        return empresas.TryFirst(e => aliases.Any(e.PossuiAlias)).TryGetValue(out Empresa? empresaAlias)
            ? new ErroAliasEmpresaJaAtribuido(empresaAlias.Id)
            : UnitResult.Success<Erro>();
    }
}
