using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>A despesa recorrente já tem despesa gravada no <see cref="Mes"/>, e só tem uma por mês.</summary>
public sealed class ErroRecorrenteJaTemDespesaMes : Erro
{
    public MesReferencia Mes { get; }

    internal ErroRecorrenteJaTemDespesaMes(MesReferencia mes)
        : base(
            "DespesasRecorrentes.JaTemDespesaMes",
            $"A despesa recorrente já tem despesa em {mes}, e só pode ter uma por mês.")
    {
        Mes = mes;
    }
}
