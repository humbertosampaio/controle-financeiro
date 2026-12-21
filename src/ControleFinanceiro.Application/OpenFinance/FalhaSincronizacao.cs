using ControleFinanceiro.Domain.Importacoes;

namespace ControleFinanceiro.Application.OpenFinance;

/// <summary>
/// Por que a sincronização inteira não aconteceu, sem nada gravado: o período escolhido foi recusado pelo domínio, ou a
/// <see cref="IFonteOpenFinance"/> não listou as conexões. A recusa de uma conta só não é falha da sincronização: vai no
/// <see cref="RecusaOrigemDto"/>.
/// </summary>
public abstract record class FalhaSincronizacao
{
    private FalhaSincronizacao()
    {
    }

    public static FalhaSincronizacao De(ErroPeriodoForaHistorico erro) => new PeriodoRecusado(erro);

    public static FalhaSincronizacao De(FalhaOpenFinance falha) => new ListagemConexoesFalhou(falha);

    /// <param name="Erro">Por que o período escolhido não serve.</param>
    public sealed record class PeriodoRecusado(ErroPeriodoForaHistorico Erro) : FalhaSincronizacao;

    /// <param name="Falha">Por que a fonte não listou as conexões.</param>
    public sealed record class ListagemConexoesFalhou(FalhaOpenFinance Falha) : FalhaSincronizacao;
}
