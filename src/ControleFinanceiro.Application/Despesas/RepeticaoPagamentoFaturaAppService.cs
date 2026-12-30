using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.Despesas;

/// <summary>
/// Repete o pagamento das faturas que trouxeram as compras, para a despesa que nasceu depois de a fatura ser
/// paga sair paga pela mesma saída. Paga tudo o que estiver cobrado e pendente na fatura, como o
/// <see cref="PagamentoFaturaService.Pagar"/> repetido com a saída que a pagou. A fatura que nenhuma saída pagou fica
/// como está. Também fica a paga por uma saída que está numa transferência própria, até o usuário desfazer uma das duas, e
/// a paga por uma saída que passou a ser aporte numa empresa dele.
/// </summary>
public sealed class RepeticaoPagamentoFaturaAppService
{
    private readonly IDespesaRepository _despesaRepository;
    private readonly ITransacaoRepository _transacaoRepository;
    private readonly ITransferenciaPropriaRepository _transferenciaPropriaRepository;
    private readonly IEmpresaRepository _empresaRepository;

    public RepeticaoPagamentoFaturaAppService(
        IDespesaRepository despesaRepository,
        ITransacaoRepository transacaoRepository,
        ITransferenciaPropriaRepository transferenciaPropriaRepository,
        IEmpresaRepository empresaRepository)
    {
        _despesaRepository = despesaRepository;
        _transacaoRepository = transacaoRepository;
        _transferenciaPropriaRepository = transferenciaPropriaRepository;
        _empresaRepository = empresaRepository;
    }

    /// <param name="cartoes">Todos os cartões do usuário, entre eles o de cada compra.</param>
    /// <param name="compras">As compras cujas faturas o pagamento repete.</param>
    /// <param name="despesasNovas">As despesas criadas no mesmo caso de uso, que o banco ainda não tem.</param>
    /// <exception cref="InvalidOperationException">
    /// Quando o pagamento repetido falha por outro motivo que não a falta de cobrança pendente, a saída em transferência
    /// própria ou o aporte: é bug.
    /// </exception>
    public async Task<RepeticaoPagamentoFaturaDto> RepetirAsync(
        CartoesUsuario cartoes,
        IEnumerable<TransacaoCartao> compras,
        IReadOnlyCollection<Despesa> despesasNovas,
        CancellationToken ct)
    {
        int despesasPagas = 0;
        TransferenciasProprias transferenciasProprias = await _transferenciaPropriaRepository.ListarAsync(ct);
        EmpresasUsuario empresasUsuario = await _empresaRepository.ListarAsync(ct);

        foreach ((Cartao cartao, FaturaCartao fatura) in FaturasCompras(cartoes, compras))
        {
            MesReferencia mesVencimento = fatura.Vencimento.Mes;
            Despesa[] despesasMes = (await _despesaRepository.ListarGravadasDoMesAsync(mesVencimento, ct))
                .Concat(despesasNovas)
                .Distinct()
                .ToArray();

            Maybe<IdTransacao> saida = PagamentoFaturaService.SaidaPagamentoFatura(fatura, despesasMes);
            if (saida.HasValue)
                despesasPagas += await PagarAsync(saida.Value, cartao, mesVencimento, cartoes, despesasMes, transferenciasProprias, empresasUsuario, ct);
        }

        return new RepeticaoPagamentoFaturaDto(despesasPagas);
    }

    /// <summary>Uma por fatura, com um dos cartões dela, que o pagamento recebe.</summary>
    private static (Cartao Cartao, FaturaCartao Fatura)[] FaturasCompras(CartoesUsuario cartoes, IEnumerable<TransacaoCartao> compras)
    {
        return compras
            .Select(compra => FaturaCompra(cartoes, compra))
            .DistinctBy(f => f.Fatura)
            .ToArray();
    }

    /// <summary>A fatura que trouxe a compra, com o cartão dela.</summary>
    private static (Cartao Cartao, FaturaCartao Fatura) FaturaCompra(CartoesUsuario cartoes, TransacaoCartao compra)
    {
        Cartao cartao = cartoes.Obter(compra.IdCartao).Value;

        return (cartao, FaturaCartao.DoCartao(cartao.Id, cartoes, compra.MesVencimentoFatura));
    }

    /// <returns>Quantas despesas a saída pagou.</returns>
    private async Task<int> PagarAsync(
        IdTransacao idSaida,
        Cartao cartao,
        MesReferencia mesVencimento,
        CartoesUsuario cartoes,
        IReadOnlyCollection<Despesa> despesasMes,
        TransferenciasProprias transferenciasProprias,
        EmpresasUsuario empresasUsuario,
        CancellationToken ct)
    {
        // A saída existe: uma despesa a guarda como o pagamento dela.
        Transacao saida = (await _transacaoRepository.ObterAsync(idSaida, ct)).Value;
        IReadOnlyList<Despesa> pagasPelaSaida = await _despesaRepository.ListarPeloPagamentoAsync(idSaida, ct);

        Result<PagamentoFatura, Erro> pagamento = PagamentoFaturaService.Pagar(
            saida,
            cartao,
            mesVencimento,
            cartoes,
            despesasMes,
            pagasPelaSaida,
            transferenciasProprias,
            empresasUsuario);
        if (pagamento.IsSuccess)
            return pagamento.Value.Pagas.Count;

        // Nada novo a pagar, ou a saída está também numa transferência própria ou é aporte: as cobranças novas ficam pendentes.
        if (pagamento.Error is ErroFaturaSemCobrancaPendente or ErroTransacaoEmTransferenciaPropria or ErroTransacaoEhAporte)
            return 0;

        throw new InvalidOperationException($"Pagamento repetido da fatura recusado: {pagamento.Error}");
    }
}
