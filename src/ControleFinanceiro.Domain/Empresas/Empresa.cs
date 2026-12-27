using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Empresas;

[ValueObject]
public readonly partial struct IdEmpresa
{
    private static Validation Validate(Guid input) => Id.Validar(input);
}

/// <summary>
/// Uma empresa do usuário, da qual ele recebe renda e na qual faz aportes. É reconhecida na transação pelo CNPJ ou pelos
/// aliases, nunca pela razão social, que só serve para exibir.
/// </summary>
public sealed class Empresa : AggregateRoot<IdEmpresa>, IPertenceAoUsuario
{
    public IdUsuario IdUsuario { get; private set; }
    public Cnpj Cnpj { get; private set; } = null!;
    public TextoObrigatorio RazaoSocial { get; private set; } = null!;
    private readonly List<AliasEmpresa> _aliases = [];

    /// <summary>Ao menos um, todos diferentes entre si.</summary>
    public IReadOnlyList<AliasEmpresa> Aliases => _aliases.AsReadOnly();

    private Empresa()
    {
    }

    private Empresa(IdEmpresa id, IdUsuario idUsuario)
        : base(id)
    {
        IdUsuario = idUsuario;
    }

    /// <remarks>
    /// Interno pois a raiz do CNPJ e o alias são de uma empresa só em cada usuário, o que só a
    /// <see cref="EmpresasUsuario"/> confere.
    /// </remarks>
    internal static Empresa Criar(IdUsuario idUsuario, Cnpj cnpj, TextoObrigatorio razaoSocial, IEnumerable<AliasEmpresa> aliases)
    {
        Empresa empresa = new(IdEmpresa.FromNewVersion7Guid(), idUsuario);
        empresa.Alterar(cnpj, razaoSocial, aliases);

        return empresa;
    }

    /// <summary>Substitui o CNPJ, a razão social e os aliases.</summary>
    /// <param name="aliases">Ao menos um; dos iguais, fica o primeiro.</param>
    /// <remarks>Interno pelo mesmo motivo do <see cref="Criar"/>.</remarks>
    /// <exception cref="ArgumentException">Quando não há alias: é bug de quem chama.</exception>
    internal void Alterar(Cnpj cnpj, TextoObrigatorio razaoSocial, IEnumerable<AliasEmpresa> aliases)
    {
        AliasEmpresa[] aliasesDiferentes = aliases.Distinct().ToArray();
        if (aliasesDiferentes.Length == 0)
            throw new ArgumentException("A empresa precisa de ao menos um alias.", nameof(aliases));

        Cnpj = cnpj;
        RazaoSocial = razaoSocial;
        _aliases.Clear();
        _aliases.AddRange(aliasesDiferentes);
    }

    /// <summary>Verdadeiro quando o CNPJ é o da empresa ou o de outro estabelecimento dela.</summary>
    public bool EhDoCnpj(Cnpj cnpj) => Cnpj.TemMesmaRaizQue(cnpj);

    public bool PossuiAlias(AliasEmpresa alias) => _aliases.Contains(alias);
}
