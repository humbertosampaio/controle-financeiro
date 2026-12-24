using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>Um estorno já devolveu a cobrança da despesa ou da parcela, e uma cobrança é devolvida uma vez só.</summary>
public sealed class ErroCobrancaJaEstornada : Erro
{
    public static readonly ErroCobrancaJaEstornada Instancia = new();

    internal ErroCobrancaJaEstornada()
        : base("Despesas.CobrancaJaEstornada", "A cobrança dessa despesa já foi estornada.")
    {
    }
}
