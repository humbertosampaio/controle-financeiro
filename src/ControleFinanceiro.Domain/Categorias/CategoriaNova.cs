using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Categorias;

/// <summary>Uma categoria nova, com o <see cref="Alias"/> quando ele vem de uma transação importada.</summary>
public sealed class CategoriaNova : IItemLoteCategorias
{
    public TextoObrigatorio Nome { get; }

    /// <summary>Nulo no cadastro manual, sem transação.</summary>
    public Alias? Alias { get; }

    public CategoriaNova(TextoObrigatorio nome, Alias? alias)
    {
        Nome = nome;
        Alias = alias;
    }
}
