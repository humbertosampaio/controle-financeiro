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
    public TextoObrigatorio Nome { get; private set; } = null!;

    private Usuario()
    {
    }

    private Usuario(IdUsuario id, TextoObrigatorio nome)
        : base(id)
    {
        Nome = nome;
    }

    public static Usuario Criar(TextoObrigatorio nome)
    {
        return new(IdUsuario.FromNewVersion7Guid(), nome);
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
