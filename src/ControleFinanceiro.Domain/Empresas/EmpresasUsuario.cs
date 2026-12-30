using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using System.Collections;

namespace ControleFinanceiro.Domain.Empresas;

/// <summary>
/// Todas as empresas de um usuário, e só as dele: o lugar das regras entre as empresas, uma por raiz de CNPJ e cada alias
/// em uma só, e da escolha entre as que um texto menciona.
/// </summary>
public sealed class EmpresasUsuario : IReadOnlyCollection<Empresa>
{
    private readonly List<Empresa> _empresas;

    /// <summary>O dono de todas as empresas.</summary>
    public IdUsuario IdUsuario { get; }

    public int Count => _empresas.Count;

    /// <summary>A empresa com o id de um agregado já gravado. Para o id que pode não ser do usuário, há o <see cref="Obter"/>.</summary>
    /// <exception cref="ArgumentException">Quando a empresa não está na coleção: é bug de quem chama.</exception>
    public Empresa this[IdEmpresa idEmpresa] =>
        Obter(idEmpresa).GetValueOrThrow(new ArgumentException("A empresa não está na coleção.", nameof(idEmpresa)));

    /// <summary>Confere que as empresas são do usuário.</summary>
    /// <remarks>
    /// Aceita a raiz de CNPJ e o alias repetidos, que duas requisições ao mesmo tempo podem gravar: recusá-los aqui impediria
    /// até a alteração que conserta o cadastro. O <see cref="Criar"/> e o <see cref="Alterar"/> os recusam.
    /// </remarks>
    /// <param name="empresas">Todas as empresas do usuário, na ordem do cadastro, que desempata a <see cref="ObterMencionadaEm"/>.</param>
    /// <exception cref="ArgumentException">Quando uma empresa é de outro usuário: é bug de quem chama.</exception>
    public EmpresasUsuario(IdUsuario idUsuario, IEnumerable<Empresa> empresas)
    {
        List<Empresa> empresasUsuario = empresas.ToList();
        empresasUsuario.ConferirDono(idUsuario, nameof(empresas));

        IdUsuario = idUsuario;
        _empresas = empresasUsuario;
    }

    /// <summary>
    /// Confere que a coleção é do usuário. A coleção de outro usuário é bug de quem chama, e não falha prevista.
    /// </summary>
    /// <param name="nomeParametro">O nome do parâmetro que recebeu a coleção, para a exceção apontá-lo.</param>
    /// <exception cref="ArgumentException">Quando a coleção é de outro usuário.</exception>
    public void ConferirDono(IdUsuario idUsuario, string nomeParametro)
    {
        if (IdUsuario != idUsuario)
            throw new ArgumentException("As empresas são de outro usuário.", nomeParametro);
    }

    /// <summary>A empresa com o id; vazio quando ela não é do usuário.</summary>
    public Maybe<Empresa> Obter(IdEmpresa idEmpresa) =>
        _empresas.TryFirst(e => e.Id == idEmpresa);

    /// <summary>
    /// A empresa cujo alias o texto traz; vazio quando ele não traz nenhum. Com mais de uma, vence a do alias que o
    /// <see cref="AliasEmpresa.ObterMencionadoEm"/> escolhe e, no empate, a cadastrada primeiro.
    /// </summary>
    public Maybe<Empresa> ObterMencionadaEm(TextoNormalizado texto)
    {
        return AliasEmpresa
            .ObterMencionadoEm(texto, _empresas.SelectMany(e => e.Aliases))
            .Bind(alias => _empresas.TryFirst(e => e.PossuiAlias(alias)));
    }

    /// <summary>A empresa que o usuário cadastra, que entra na coleção.</summary>
    /// <remarks>
    /// Interno pois a coleção não conhece o nome do usuário, que só o <see cref="Services.EmpresaFactory"/> confere.
    /// </remarks>
    internal Result<Empresa, Erro> Criar(Cnpj cnpj, TextoObrigatorio razaoSocial, IReadOnlyCollection<AliasEmpresa> aliases)
    {
        return Conferir(_empresas, cnpj, aliases)
            .Map(() => Empresa.Criar(IdUsuario, cnpj, razaoSocial, aliases))
            .Tap(_empresas.Add);
    }

    /// <summary>Substitui o CNPJ, a razão social e os aliases da empresa, que não conflita com ela mesma.</summary>
    /// <remarks>Interno pelo mesmo motivo do <see cref="Criar"/>.</remarks>
    /// <exception cref="ArgumentException">Quando a empresa não está na coleção.</exception>
    internal UnitResult<Erro> Alterar(Empresa empresa, Cnpj cnpj, TextoObrigatorio razaoSocial, IReadOnlyCollection<AliasEmpresa> aliases)
    {
        if (!_empresas.Contains(empresa))
            throw new ArgumentException("A empresa não está entre as empresas do usuário.", nameof(empresa));

        return Conferir(_empresas.Where(e => e != empresa).ToArray(), cnpj, aliases)
            .Tap(() => empresa.Alterar(cnpj, razaoSocial, aliases));
    }

    public IEnumerator<Empresa> GetEnumerator() => _empresas.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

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
