using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;

namespace ControleFinanceiro.Application.IA.Escritas;

/// <summary>
/// Carrega o que disputa o vínculo num mês, para a trava do vínculo automático conferir se o par é único. O que conta como
/// já vinculado é a <see cref="IVisaoConciliacao"/> que decide, e a saída que pagou uma fatura, a que está numa transferência
/// própria e o aporte numa empresa do usuário não disputam. A despesa só prevista disputa como a gravada. Os repositórios
/// enxergam só o usuário atual.
/// </summary>
public sealed class DisputaVinculoParaModeloService
{
    private readonly ITransacaoContaRepository _transacoesConta;
    private readonly ITransacaoCartaoRepository _transacoesCartao;
    private readonly IDespesaRepository _despesas;
    private readonly IPagamentoFaturaRepository _pagamentosFaturas;
    private readonly ITransferenciaPropriaRepository _transferenciasProprias;
    private readonly IEmpresaRepository _empresas;
    private readonly DespesasMesAppService _despesasMesAppService;
    private readonly IVisaoConciliacao _visaoConciliacao;

    public DisputaVinculoParaModeloService(
        ITransacaoContaRepository transacoesConta,
        ITransacaoCartaoRepository transacoesCartao,
        IDespesaRepository despesas,
        IPagamentoFaturaRepository pagamentosFaturas,
        ITransferenciaPropriaRepository transferenciasProprias,
        IEmpresaRepository empresas,
        DespesasMesAppService despesasMesAppService,
        IVisaoConciliacao visaoConciliacao)
    {
        _transacoesConta = transacoesConta;
        _transacoesCartao = transacoesCartao;
        _despesas = despesas;
        _pagamentosFaturas = pagamentosFaturas;
        _transferenciasProprias = transferenciasProprias;
        _empresas = empresas;
        _despesasMesAppService = despesasMesAppService;
        _visaoConciliacao = visaoConciliacao;
    }

    /// <param name="mesDespesa">
    /// O <see cref="Transacao.MesDespesa"/>: a compra do cartão entra no mês em que a fatura vence, e não no da data dela.
    /// </param>
    public async Task<DisputaVinculoMes> CarregarAsync(MesReferencia mesDespesa, CancellationToken cancellationToken)
    {
        IReadOnlyList<TransacaoConta> transacoesConta = await _transacoesConta.ListarDoMesAsync(mesDespesa, cancellationToken);
        IReadOnlyList<TransacaoCartao> transacoesCartao = await _transacoesCartao.ListarFaturaEmAsync(mesDespesa, cancellationToken);
        PagamentosFaturas pagamentosFaturas = await _pagamentosFaturas.ListarAsync(cancellationToken);
        TransferenciasProprias transferenciasProprias = await _transferenciasProprias.ListarAsync(cancellationToken);
        EmpresasUsuario empresasUsuario = await _empresas.ListarAsync(cancellationToken);
        Transacao[] saidas = transacoesConta
            .Concat<Transacao>(transacoesCartao)
            .Where(transacao => ConferenciaSaidaService.PodePagarOuCobrarDespesa(transacao, transferenciasProprias, empresasUsuario))
            .Where(transacao => !pagamentosFaturas.UsaTransacao(transacao.Id))
            .ToArray();

        IReadOnlyList<Despesa> despesasQueUsam = await _despesas.ListarQueUsamAsync(saidas, cancellationToken);
        DespesasMes despesasMes = await _despesasMesAppService.ListarAsync(mesDespesa, cancellationToken);

        return new DisputaVinculoMes(
            saidas.Where(saida => _visaoConciliacao.TransacaoAguardaVinculo(saida, despesasQueUsam)).ToArray(),
            despesasMes
                .Select(despesaMes => despesaMes.Despesa)
                .Where(despesa => _visaoConciliacao.DespesaAguardaVinculo(despesa, mesDespesa))
                .ToArray());
    }
}
