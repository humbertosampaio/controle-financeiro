using ControleFinanceiro.Domain.Beneficiarios.Eventos;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Beneficiarios;

[ValueObject]
public readonly partial struct IdBeneficiario
{
    private static Validation Validate(Guid input) => Id.Validar(input);
}

/// <summary>
/// Quem recebeu o dinheiro de uma saída. É reconhecido na transação só pelos aliases, nunca pelo nome, que o usuário
/// escolhe livremente.
/// </summary>
public sealed class Beneficiario : AggregateRoot<IdBeneficiario>, IPertenceAoUsuario
{
    public IdUsuario IdUsuario { get; private set; }
    public TextoObrigatorio Nome { get; private set; } = null!;

    /// <summary>A categoria do que foi pago a ele e não tem categoria própria. O usuário a define; sem isso, é nula.</summary>
    public IdCategoriaDespesa? IdCategoria { get; private set; }

    private readonly List<AliasBeneficiario> _aliases = [];
    public IReadOnlyList<AliasBeneficiario> Aliases => _aliases.AsReadOnly();

    private Beneficiario()
    {
    }

    private Beneficiario(IdBeneficiario id, IdUsuario idUsuario, TextoObrigatorio nome)
        : base(id)
    {
        IdUsuario = idUsuario;
        Nome = nome;
    }

    /// <remarks>
    /// Interno pois um alias aponta para um beneficiário só em cada usuário, e só a <see cref="BeneficiariosUsuario"/>,
    /// que reúne os beneficiários do usuário, confere isso.
    /// </remarks>
    internal static Beneficiario Criar(IdUsuario idUsuario, TextoObrigatorio nome) =>
        new(IdBeneficiario.FromNewVersion7Guid(), idUsuario, nome);

    /// <remarks>
    /// Interno pelo mesmo motivo do <see cref="Criar"/>. O alias que o beneficiário já tem não muda nada. O alias novo
    /// registra o <see cref="AliasBeneficiarioAdicionadoEvent"/>.
    /// </remarks>
    /// <returns>Se o alias foi adicionado, ou seja, se o beneficiário ainda não o tinha.</returns>
    internal bool AdicionarAlias(Alias alias)
    {
        if (PossuiAlias(alias))
            return false;

        _aliases.Add(AliasBeneficiario.Criar(alias, IdUsuario));
        RegistrarEvento(new AliasBeneficiarioAdicionadoEvent(IdUsuario, Id, alias.TextoOriginal));
        return true;
    }

    /// <summary>O alias que o beneficiário não tem não muda nada.</summary>
    public void RemoverAlias(Alias alias) => _aliases.RemoveAll(a => a.Alias == alias);

    public void Renomear(TextoObrigatorio nome) => Nome = nome;

    /// <remarks>
    /// Interno pois só o <see cref="Services.AlteracaoCategoriaBeneficiarioService"/>, que recebe a categoria, confere que ela
    /// é do mesmo usuário.
    /// </remarks>
    internal void AlterarCategoria(IdCategoriaDespesa idCategoria) => IdCategoria = idCategoria;

    /// <summary>A categoria continua existindo. Sem categoria definida, não muda nada.</summary>
    public void DesassociarCategoria() => IdCategoria = null;

    /// <summary>
    /// Verdadeiro quando o alias é um dos do beneficiário. O alias nulo, do lançamento cujo texto não serve de alias, não é
    /// de ninguém.
    /// </summary>
    public bool PossuiAlias(Alias? alias) => _aliases.Exists(a => a.Alias == alias);

    /// <summary>
    /// O nome e os aliases mascarados e sem os CPF e CNPJ, na forma de comparar. Fica de fora o que era só documento.
    /// </summary>
    /// <remarks>Método, e não propriedade, para o EF não tomar a lista como navegação.</remarks>
    public IReadOnlyList<TextoNormalizado> NomesSemDocumentos()
    {
        return _aliases
            .Select(a => a.Alias.TextoOriginal)
            .Prepend(Nome)
            .Select(texto => ((DocumentoMascarado)texto).SemDocumentos)
            .Where(semDocumentos => semDocumentos.TemConteudo)
            .Select(semDocumentos => TextoNormalizado.Criar(semDocumentos))
            .ToArray();
    }
}
