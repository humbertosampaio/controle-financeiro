using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>A compra é de um mês anterior ao <see cref="MesInicio"/> da despesa recorrente.</summary>
public sealed class ErroCompraAnteriorInicioRecorrente : Erro
{
    public MesInicioRecorrente MesInicio { get; }

    internal ErroCompraAnteriorInicioRecorrente(MesInicioRecorrente mesInicio)
        : base(
            "Despesas.CompraAnteriorInicioRecorrente",
            $"A despesa recorrente começa em {mesInicio}: antecipe o início dela para ligar uma compra anterior.")
    {
        MesInicio = mesInicio;
    }
}
