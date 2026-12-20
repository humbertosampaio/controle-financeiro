using Ardalis.SmartEnum;

namespace ControleFinanceiro.Domain.Cartoes;

/// <summary>De onde saiu o ciclo da fatura do cartão.</summary>
public sealed class OrigemCicloFatura : SmartEnum<OrigemCicloFatura>
{
    /// <summary>O ciclo fixo no código, do cartão que a importação criou sem as datas da fatura na fonte.</summary>
    public static readonly OrigemCicloFatura Padrao = new("Padrao", 0);

    /// <summary>O ciclo estimado das datas de vencimento e de fechamento das faturas do cartão no Open Finance.</summary>
    public static readonly OrigemCicloFatura OpenFinance = new("OpenFinance", 1);

    /// <summary>O ciclo que o usuário cadastrou ou corrigiu.</summary>
    public static readonly OrigemCicloFatura Usuario = new("Usuario", 2);

    private OrigemCicloFatura(string name, int value) : base(name, value)
    {
    }
}
