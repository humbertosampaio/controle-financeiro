using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.Importacoes;

/// <summary>
/// Escolhe o leitor da fatura pela fonte, em qualquer rota: a fonte cujo arquivo não traz o vencimento é lido com a data
/// que o usuário informou.
/// </summary>
public sealed class LeituraFaturaAppService
{
    private readonly IEnumerable<ILeitorFatura> _leitores;
    private readonly IEnumerable<ILeitorFaturaVencimentoInformado> _leitoresVencimentoInformado;

    public LeituraFaturaAppService(IEnumerable<ILeitorFatura> leitores, IEnumerable<ILeitorFaturaVencimentoInformado> leitoresVencimentoInformado)
    {
        _leitores = leitores;
        _leitoresVencimentoInformado = leitoresVencimentoInformado;
    }

    /// <param name="fonte">Uma fonte de fatura.</param>
    /// <param name="vencimento">Presente quando a fonte é de vencimento informado; nos outros, não é lido.</param>
    /// <exception cref="InvalidOperationException">Quando a fonte é de vencimento informado e a data não veio.</exception>
    public Task<Result<Fatura, FalhaLeituraArquivo>> LerAsync(
        FonteImportacao fonte,
        Stream arquivo,
        Maybe<VencimentoFatura> vencimento,
        CancellationToken ct)
    {
        if (!FonteImportacao.FaturasVencimentoInformado.Contains(fonte))
            return _leitores.Single(l => l.Fonte == fonte).LerAsync(arquivo, ct);

        VencimentoFatura informado = vencimento.GetValueOrThrow($"A fonte {fonte.Value} pede o vencimento da fatura.");
        return _leitoresVencimentoInformado.Single(l => l.Fonte == fonte).LerAsync(arquivo, informado, ct);
    }
}
