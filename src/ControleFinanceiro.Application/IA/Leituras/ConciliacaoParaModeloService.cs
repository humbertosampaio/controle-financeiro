using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.IA.Leituras;

/// <summary>
/// As leituras de que a conciliação precisa, já como tipos de saída: as saídas do mês ainda sem vínculo e as despesas do
/// mês que as esperam, com o beneficiário. O que conta como já vinculado é a <see cref="IVisaoConciliacao"/> que decide.
/// Os repositórios enxergam só o usuário atual. O mês vem do modelo e pode ser inválido: a falha volta no envelope, com
/// mensagem fixa.
/// </summary>
public sealed class ConciliacaoParaModeloService
{
    private readonly ITransacaoRepository _transacoes;
    private readonly IDespesaRepository _despesas;
    private readonly IBeneficiarioRepository _beneficiarios;
    private readonly IPagamentoFaturaRepository _pagamentosFaturas;
    private readonly ITransferenciaPropriaRepository _transferenciasProprias;
    private readonly IEmpresaRepository _empresas;
    private readonly DespesasMesAppService _despesasMesAppService;
    private readonly IVisaoConciliacao _visaoConciliacao;

    public ConciliacaoParaModeloService(
        ITransacaoRepository transacoes,
        IDespesaRepository despesas,
        IBeneficiarioRepository beneficiarios,
        IPagamentoFaturaRepository pagamentosFaturas,
        ITransferenciaPropriaRepository transferenciasProprias,
        IEmpresaRepository empresas,
        DespesasMesAppService despesasMesAppService,
        IVisaoConciliacao visaoConciliacao)
    {
        _transacoes = transacoes;
        _despesas = despesas;
        _beneficiarios = beneficiarios;
        _pagamentosFaturas = pagamentosFaturas;
        _transferenciasProprias = transferenciasProprias;
        _empresas = empresas;
        _despesasMesAppService = despesasMesAppService;
        _visaoConciliacao = visaoConciliacao;
    }

    /// <summary>
    /// As saídas do mês, da conta e do cartão, que não pagaram nem cobraram nenhuma despesa. Ficam de fora as entradas, a
    /// saída que pagou uma fatura, a que está numa transferência própria e o aporte numa empresa do usuário, que não são
    /// despesa.
    /// </summary>
    public async Task<TransacoesDoMesParaModelo> ListarTransacoesSemVinculoAsync(int mes, int ano, CancellationToken cancellationToken)
    {
        Result<MesReferencia> mesValido = MesReferencia.Criar(mes, ano);
        if (mesValido.IsFailure)
            return TransacoesDoMesParaModelo.Falha(ErrosParaModelo.Consulta.MesInvalido);

        MesReferencia mesReferencia = mesValido.Value;

        IReadOnlyList<Transacao> transacoes = await _transacoes.ListarDoMesAsync(mesReferencia, cancellationToken);
        PagamentosFaturas pagamentosFaturas = await _pagamentosFaturas.ListarAsync(cancellationToken);
        TransferenciasProprias transferenciasProprias = await _transferenciasProprias.ListarAsync(cancellationToken);
        EmpresasUsuario empresasUsuario = await _empresas.ListarAsync(cancellationToken);
        Transacao[] saidas = transacoes
            .Where(transacao => ConferenciaSaidaService.PodePagarOuCobrarDespesa(transacao, transferenciasProprias, empresasUsuario))
            .Where(transacao => !pagamentosFaturas.UsaTransacao(transacao.Id))
            .ToArray();
        IReadOnlyList<Despesa> despesasQueUsam = await _despesas.ListarQueUsamAsync(saidas, cancellationToken);

        return TransacoesDoMesParaModelo.De(
            mesReferencia,
            saidas
                .Where(saida => _visaoConciliacao.TransacaoAguardaVinculo(saida, despesasQueUsam))
                .Select(saida => saida.ParaModelo())
                .ToArray());
    }

    /// <summary>
    /// As despesas do mês, de qualquer tipo, gravadas ou só previstas, que aguardam a transação delas, cada uma com o
    /// beneficiário. A do cartão já cobrada fica de fora, e a que está a conferir vem indicada. Nada é gravado.
    /// </summary>
    public async Task<DespesasPendentesDoMesParaModelo> ListarDespesasPendentesAsync(int mes, int ano, CancellationToken cancellationToken)
    {
        Result<MesReferencia> mesValido = MesReferencia.Criar(mes, ano);
        if (mesValido.IsFailure)
            return DespesasPendentesDoMesParaModelo.Falha(ErrosParaModelo.Consulta.MesInvalido);

        MesReferencia mesReferencia = mesValido.Value;

        DespesasMes despesasMes = await _despesasMesAppService.ListarAsync(mesReferencia, cancellationToken);
        BeneficiariosUsuario beneficiarios = await _beneficiarios.ListarAsync(cancellationToken);

        return DespesasPendentesDoMesParaModelo.De(
            mesReferencia,
            despesasMes
                .Where(despesaMes => _visaoConciliacao.DespesaAguardaVinculo(despesaMes.Despesa, mesReferencia))
                .Select(despesaMes => despesaMes.ParaModelo(
                    beneficiarios[despesaMes.Despesa.IdBeneficiario],
                    _visaoConciliacao.DespesaEstaAConferir(despesaMes)))
                .ToArray());
    }
}
