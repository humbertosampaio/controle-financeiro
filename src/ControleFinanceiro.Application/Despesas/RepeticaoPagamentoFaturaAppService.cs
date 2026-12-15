using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.Despesas;

/// <summary>
/// Repete, sem gravar, o pagamento das faturas que trouxeram as compras, para a despesa que nasceu depois de a fatura ser
/// paga sair paga pela mesma saída. Paga tudo o que estiver cobrado e pendente na fatura, como o
/// <see cref="PagamentoFaturaService.Pagar"/> repetido. A fatura que nenhuma saída pagou fica como está, e a que mais de
/// uma pagou também: só quem liga sabe qual saída usar.
/// </summary>
public sealed class RepeticaoPagamentoFaturaAppService
{
    private readonly IDespesaRepository _despesaRepository;
    private readonly ITransacaoRepository _transacaoRepository;

    public RepeticaoPagamentoFaturaAppService(IDespesaRepository despesaRepository, ITransacaoRepository transacaoRepository)
    {
        _despesaRepository = despesaRepository;
        _transacaoRepository = transacaoRepository;
    }

    /// <param name="cartoes">Todos os cartões do usuário, entre eles o de cada compra.</param>
    /// <param name="compras">As compras cujas faturas o pagamento repete.</param>
    /// <param name="despesasNovas">As despesas criadas no mesmo caso de uso, que o banco ainda não tem.</param>
    /// <exception cref="InvalidOperationException">
    /// Quando o pagamento repetido falha por outro motivo que não a falta de cobrança pendente: é bug.
    /// </exception>
    public async Task<RepeticaoPagamentoFaturaDto> RepetirAsync(
        IReadOnlyCollection<Cartao> cartoes,
        IEnumerable<TransacaoCartao> compras,
        IReadOnlyCollection<Despesa> despesasNovas,
        CancellationToken ct)
    {
        int despesasPagas = 0;
        int faturasPagasPorVariasSaidas = 0;

        foreach ((Cartao cartao, FaturaCartao fatura) in FaturasCompras(cartoes, compras))
        {
            MesReferencia mesVencimento = fatura.Vencimento.Mes;
            Despesa[] despesasMes = (await _despesaRepository.ListarDoMesAsync(mesVencimento, ct))
                .Concat(despesasNovas)
                .Distinct()
                .ToArray();

            IReadOnlyList<IdTransacao> saidas = PagamentoFaturaService.SaidasPagamentoFatura(fatura, despesasMes);
            if (saidas.Count > 1)
                faturasPagasPorVariasSaidas++;
            else if (saidas.Count == 1)
                despesasPagas += await PagarAsync(saidas[0], cartao, mesVencimento, cartoes, despesasMes, ct);
        }

        return new RepeticaoPagamentoFaturaDto(despesasPagas, faturasPagasPorVariasSaidas);
    }

    /// <summary>Uma por fatura, com um dos cartões dela, que o pagamento recebe.</summary>
    private static (Cartao Cartao, FaturaCartao Fatura)[] FaturasCompras(IReadOnlyCollection<Cartao> cartoes, IEnumerable<TransacaoCartao> compras)
    {
        return compras
            .Select(compra => FaturaCompra(cartoes, compra))
            .DistinctBy(f => f.Fatura)
            .ToArray();
    }

    /// <summary>A fatura que trouxe a compra, com o cartão dela.</summary>
    private static (Cartao Cartao, FaturaCartao Fatura) FaturaCompra(IReadOnlyCollection<Cartao> cartoes, TransacaoCartao compra)
    {
        Cartao cartao = cartoes.First(c => c.Id == compra.IdCartao);

        return (cartao, FaturaCartao.DoCartao(cartao.Id, cartoes, compra.MesVencimentoFatura));
    }

    /// <returns>Quantas despesas a saída pagou.</returns>
    private async Task<int> PagarAsync(
        IdTransacao idSaida,
        Cartao cartao,
        MesReferencia mesVencimento,
        IReadOnlyCollection<Cartao> cartoes,
        IReadOnlyCollection<Despesa> despesasMes,
        CancellationToken ct)
    {
        // A saída existe: uma despesa a guarda como o pagamento dela.
        Transacao saida = (await _transacaoRepository.ObterAsync(idSaida, ct)).Value;
        IReadOnlyList<Despesa> pagasPelaSaida = await _despesaRepository.ListarPeloPagamentoAsync(idSaida, ct);

        Result<PagamentoFatura, Erro> pagamento = PagamentoFaturaService.Pagar(saida, cartao, mesVencimento, cartoes, despesasMes, pagasPelaSaida);
        if (pagamento.IsSuccess)
            return pagamento.Value.Pagas.Count;

        // Nada novo a pagar: as cobranças da fatura já estavam pagas.
        if (pagamento.Error is ErroFaturaSemCobrancaPendente)
            return 0;

        throw new InvalidOperationException($"Pagamento repetido da fatura recusado: {pagamento.Error.Codigo}");
    }
}
