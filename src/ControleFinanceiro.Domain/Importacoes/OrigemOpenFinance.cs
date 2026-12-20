using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>
/// Uma conta ou um cartão que uma conexão do Open Finance dá a ler: a <see cref="ContaOpenFinance"/> ou o
/// <see cref="CartaoOpenFinance"/>.
/// </summary>
public abstract class OrigemOpenFinance : ValueObject
{
    public Banco Banco { get; }

    /// <summary>Com o que se pede a leitura da origem à fonte, na mesma sincronização.</summary>
    public ReferenciaOpenFinance Referencia { get; }

    protected OrigemOpenFinance(Banco banco, ReferenciaOpenFinance referencia)
    {
        Banco = banco;
        Referencia = referencia;
    }

    /// <summary>Os componentes de igualdade que só a filha tem.</summary>
    protected abstract IEnumerable<object?> ComponentesIgualdadeOrigem();

    protected sealed override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Banco;
        yield return Referencia;

        foreach (object? componente in ComponentesIgualdadeOrigem())
            yield return componente;
    }
}
