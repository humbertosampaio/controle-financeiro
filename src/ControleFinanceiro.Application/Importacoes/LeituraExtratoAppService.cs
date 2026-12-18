using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.Importacoes;

/// <summary>
/// Escolhe o leitor do extrato pela fonte, em qualquer rota: a fonte cujo arquivo não traz a conta é lido com o
/// sufixo que o usuário informou.
/// </summary>
public sealed class LeituraExtratoAppService
{
    private readonly IEnumerable<ILeitorExtrato> _leitores;
    private readonly IEnumerable<ILeitorExtratoContaInformada> _leitoresContaInformada;

    public LeituraExtratoAppService(IEnumerable<ILeitorExtrato> leitores, IEnumerable<ILeitorExtratoContaInformada> leitoresContaInformada)
    {
        _leitores = leitores;
        _leitoresContaInformada = leitoresContaInformada;
    }

    /// <param name="fonte">Uma fonte de extrato.</param>
    /// <param name="sufixoConta">Presente quando a fonte é de conta informada; nos outros, não é lido.</param>
    /// <exception cref="InvalidOperationException">Quando a fonte é de conta informada e o sufixo não veio.</exception>
    public Task<Result<ExtratoArquivo, FalhaLeituraArquivo>> LerAsync(
        FonteImportacao fonte,
        Stream arquivo,
        Maybe<SufixoConta> sufixoConta,
        CancellationToken ct)
    {
        if (FonteImportacao.ExtratosContaInformada.Contains(fonte))
        {
            return _leitoresContaInformada
                .Single(l => l.Fonte == fonte)
                .LerAsync(arquivo, sufixoConta.GetValueOrThrow($"A fonte {fonte.Value} pede o sufixo da conta."), ct);
        }

        return _leitores.Single(l => l.Fonte == fonte).LerAsync(arquivo, ct);
    }
}
