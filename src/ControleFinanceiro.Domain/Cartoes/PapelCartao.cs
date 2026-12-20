using Ardalis.SmartEnum;

namespace ControleFinanceiro.Domain.Cartoes;

/// <summary>
/// O papel do cartão na conta-cartão do banco, cujos cartões saem todos na mesma fatura. O principal vigente é um só por
/// banco, e é a ele que o pagamento da fatura pertence.
/// </summary>
public sealed class PapelCartao : SmartEnum<PapelCartao>
{
    /// <summary>O cartão que ninguém classificou: a fonte o mostra só nos lançamentos, sem dizer o papel dele.</summary>
    public static readonly PapelCartao AClassificar = new("AClassificar", 0);

    /// <summary>O cartão principal vigente da conta-cartão.</summary>
    public static readonly PapelCartao Principal = new("Principal", 1);

    /// <summary>O cartão adicional, físico, de um dependente ou do próprio titular.</summary>
    public static readonly PapelCartao Adicional = new("Adicional", 2);

    /// <summary>O cartão virtual, para compras on-line.</summary>
    public static readonly PapelCartao Virtual = new("Virtual", 3);

    /// <summary>O principal que outro substituiu, cancelado, mas que ainda pode ter parcelas na fatura.</summary>
    public static readonly PapelCartao Substituido = new("Substituido", 4);

    private PapelCartao(string name, int value) : base(name, value)
    {
    }
}
