using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.IA.Leituras;

/// <summary>
/// O gabarito da avaliação do agente num mês: os vínculos confirmados das despesas previstas, pela
/// <see cref="Despesa.TransacaoVinculoConfirmado"/>. Entram as saídas do mês vinculadas assim e as despesas do mês cuja
/// transação vinculada cai em outro mês. O agente o chama e nunca o manda ao modelo. Os repositórios enxergam só o
/// usuário atual. O mês pode ser inválido: a falha volta no envelope, com mensagem fixa.
/// </summary>
public sealed class GabaritoConciliacaoParaModeloService
{
    private readonly ITransacaoRepository _transacoes;
    private readonly IDespesaRepository _despesas;
    private readonly IBeneficiarioRepository _beneficiarios;

    public GabaritoConciliacaoParaModeloService(
        ITransacaoRepository transacoes,
        IDespesaRepository despesas,
        IBeneficiarioRepository beneficiarios)
    {
        _transacoes = transacoes;
        _despesas = despesas;
        _beneficiarios = beneficiarios;
    }

    public async Task<VinculosConfirmadosDoMesParaModelo> ListarAsync(int mes, int ano, CancellationToken cancellationToken)
    {
        Result<MesReferencia> mesValido = MesReferencia.Criar(mes, ano);
        if (mesValido.IsFailure)
            return VinculosConfirmadosDoMesParaModelo.Falha(ErrosParaModelo.Consulta.MesInvalido);

        MesReferencia mesReferencia = mesValido.Value;

        IReadOnlyList<Transacao> transacoes = await _transacoes.ListarDoMesAsync(mesReferencia, cancellationToken);
        Dictionary<IdTransacao, Transacao> saidasPorId = transacoes
            .Where(transacao => transacao.EhSaida)
            .ToDictionary(saida => saida.Id);
        IReadOnlyList<Despesa> despesasQueUsam = await _despesas.ListarQueUsamAsync(saidasPorId.Values, cancellationToken);
        IReadOnlyList<Despesa> despesasMes = await _despesas.ListarGravadasDoMesAsync(mesReferencia, cancellationToken);
        IReadOnlyList<Beneficiario> beneficiarios = await _beneficiarios.ListarAsync(cancellationToken);
        Dictionary<IdBeneficiario, Beneficiario> beneficiariosPorId = beneficiarios.ToDictionary(beneficiario => beneficiario.Id);

        IEnumerable<VinculoConfirmadoParaModelo> vinculosTransacaoNoMes = despesasQueUsam
            .Where(despesa => despesa.TemVinculoConfirmado && saidasPorId.ContainsKey(despesa.TransacaoVinculoConfirmado.Value))
            .Select(despesa => VinculoTransacaoMes(
                saidasPorId[despesa.TransacaoVinculoConfirmado.Value],
                despesa,
                beneficiariosPorId[despesa.IdBeneficiario],
                mesReferencia));
        IEnumerable<VinculoConfirmadoParaModelo> vinculosTransacaoOutroMes = despesasMes
            .Where(despesa => despesa.TemVinculoConfirmado && !saidasPorId.ContainsKey(despesa.TransacaoVinculoConfirmado.Value))
            .Select(despesa => VinculoConfirmadoParaModelo.De(
                despesa.TransacaoVinculoConfirmado.Value,
                despesa.Id,
                despesaNoMes: true,
                transacaoNoMes: false,
                apenasDocumento: false));

        return VinculosConfirmadosDoMesParaModelo.De(mesReferencia, vinculosTransacaoNoMes.Concat(vinculosTransacaoOutroMes).ToArray());
    }

    /// <remarks>O elo pelo documento só se mede quando a despesa também é do mês, o grupo que entra na taxa de acerto.</remarks>
    private static VinculoConfirmadoParaModelo VinculoTransacaoMes(Transacao saida, Despesa despesa, Beneficiario beneficiario, MesReferencia mesReferencia)
    {
        bool despesaNoMes = despesa.TemPagamentoNoMes(mesReferencia);

        return VinculoConfirmadoParaModelo.De(
            saida.Id,
            despesa.Id,
            despesaNoMes,
            transacaoNoMes: true,
            apenasDocumento: despesaNoMes && EloDocumentoService.IdentificaBeneficiarioApenasPeloDocumento(saida, beneficiario));
    }
}
