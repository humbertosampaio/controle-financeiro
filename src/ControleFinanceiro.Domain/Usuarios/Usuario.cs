using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Usuarios;

[ValueObject]
public readonly partial struct IdUsuario
{
    private static Validation Validate(Guid input) => Id.Validar(input);
}

public sealed class Usuario : AggregateRoot<IdUsuario>
{
    /// <summary>Com menos palavras, o nome não identifica o usuário: um primeiro nome sozinho pode ser de qualquer pessoa.</summary>
    private const int QuantidadeMinimaPalavrasNome = 2;

    public TextoObrigatorio Nome { get; private set; } = null!;
    public ReaisNaoNegativo RendaBruta { get; private set; } = null!;

    private readonly List<DescontoSalarial> _descontosSalariais = [];
    public IReadOnlyList<DescontoSalarial> DescontosSalariais => _descontosSalariais;

    public Reais RendaLiquida => RendaBruta - _descontosSalariais.Sum(desconto => desconto.Valor);

    private Usuario()
    {
    }

    private Usuario(
        IdUsuario id,
        TextoObrigatorio nome,
        ReaisNaoNegativo rendaBruta,
        IEnumerable<DescontoSalarial> descontosSalariais)
            : base(id)
    {
        Nome = nome;
        RendaBruta = rendaBruta;
        _descontosSalariais = descontosSalariais.ToList();
    }

    public static Usuario Criar(
        TextoObrigatorio nome,
        ReaisNaoNegativo rendaBruta,
        IEnumerable<DescontoSalarial> descontosSalariais)
    {
        return new(IdUsuario.FromNewVersion7Guid(), nome, rendaBruta, descontosSalariais);
    }

    /// <summary>
    /// Verdadeiro quando o <paramref name="texto"/> traz todas as palavras do <see cref="Nome"/>, inteiras e em qualquer
    /// ordem. O nome de uma palavra só nunca é reconhecido.
    /// </summary>
    public bool EhMencionadoEm(TextoNormalizado texto)
    {
        TextoNormalizado nome = (TextoNormalizado)Nome;

        return nome.QuantidadePalavras >= QuantidadeMinimaPalavrasNome
            && texto.ContemPalavras(nome);
    }

    /// <summary>
    /// Verdadeiro quando o <paramref name="texto"/> não distingue ninguém do usuário: todas as palavras dele estão no
    /// <see cref="Nome"/>, em qualquer ordem, ou ele traz palavras seguidas do nome escritas juntas. Vale também para o texto
    /// sem palavras.
    /// </summary>
    public bool NomeContem(TextoNormalizado texto)
    {
        TextoNormalizado nome = (TextoNormalizado)Nome;
        return nome.ContemPalavras(texto) || nome.ContemSequencia(texto);
    }
}
