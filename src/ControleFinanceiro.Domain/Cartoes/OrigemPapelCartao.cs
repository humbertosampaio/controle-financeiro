using Ardalis.SmartEnum;

namespace ControleFinanceiro.Domain.Cartoes;

/// <summary>De onde saiu o papel do cartão.</summary>
public sealed class OrigemPapelCartao : SmartEnum<OrigemPapelCartao>
{
    /// <summary>O papel derivado da conta-cartão no Open Finance, que a importação pode trocar.</summary>
    public static readonly OrigemPapelCartao OpenFinance = new("OpenFinance", 0);

    /// <summary>O papel que o usuário cadastrou ou corrigiu, que a importação não troca.</summary>
    public static readonly OrigemPapelCartao Usuario = new("Usuario", 1);

    private OrigemPapelCartao(string name, int value) : base(name, value)
    {
    }
}
