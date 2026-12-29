using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// O primeiro mês de referência em que a despesa recorrente vale. No crédito, é o mês do vencimento da fatura, e não o da
/// compra.
/// </summary>
public sealed class MesInicioRecorrente : SimpleValueObject<MesReferencia>
{
    /// <summary>01/1970, o primeiro mês que um Guid v7 representa.</summary>
    public static readonly MesReferencia Minimo = DateOnly.FromDateTime(DateTime.UnixEpoch);

    private MesInicioRecorrente(MesReferencia value) : base(value)
    {
    }

    public static Result<MesInicioRecorrente> Criar(MesReferencia mes)
    {
        return Result.SuccessIf(
            mes >= Minimo,
            value: new MesInicioRecorrente(mes),
            $"O mês de início de uma despesa recorrente deve ser {Minimo} ou posterior. Valor fornecido: {mes}");
    }

    /// <summary>Se a recorrente que começa neste mês já vale no mês de referência: do início, inclusive, em diante.</summary>
    public bool Alcanca(MesReferencia mesReferencia) => mesReferencia >= Value;

    public static explicit operator MesInicioRecorrente(MesReferencia mes) => Criar(mes).Value;

    public static explicit operator MesInicioRecorrente((int Mes, int Ano) mes) => Criar((MesReferencia)mes).Value;

    public static explicit operator MesInicioRecorrente(DateOnly data) => Criar(data).Value;
}
