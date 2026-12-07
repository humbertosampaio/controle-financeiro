using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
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
    private readonly IVisaoConciliacao _visaoConciliacao;

    public ConciliacaoParaModeloService(
        ITransacaoRepository transacoes,
        IDespesaRepository despesas,
        IBeneficiarioRepository beneficiarios,
        IVisaoConciliacao visaoConciliacao)
    {
        _transacoes = transacoes;
        _despesas = despesas;
        _beneficiarios = beneficiarios;
        _visaoConciliacao = visaoConciliacao;
    }

    /// <summary>As saídas do mês, da conta e do cartão, que nenhuma despesa pagou nem cobrou. Entradas ficam de fora.</summary>
    public async Task<TransacoesDoMesParaModelo> ListarTransacoesSemVinculoAsync(int mes, int ano, CancellationToken cancellationToken)
    {
        Result<MesReferencia> mesValido = MesReferencia.Criar(mes, ano);
        if (mesValido.IsFailure)
            return TransacoesDoMesParaModelo.Falha(ErrosParaModelo.Consulta.MesInvalido);

        MesReferencia mesReferencia = mesValido.Value;

        IReadOnlyList<Transacao> transacoes = await _transacoes.ListarDoMesAsync(mesReferencia, cancellationToken);
        Transacao[] saidas = transacoes.Where(transacao => transacao.EhSaida).ToArray();
        IReadOnlyList<Despesa> despesasQueUsam = await _despesas.ListarQueUsamAsync(saidas, cancellationToken);

        return TransacoesDoMesParaModelo.De(
            mesReferencia,
            saidas
                .Where(saida => _visaoConciliacao.TransacaoAguardaVinculo(saida, despesasQueUsam))
                .Select(saida => saida.ParaModelo())
                .ToArray());
    }

    /// <summary>
    /// As despesas do mês, de qualquer tipo, que aguardam a transação que as liga ao extrato, cada uma com o beneficiário.
    /// A recorrente que ainda não gerou a despesa do mês fica de fora, e a do cartão já cobrada também.
    /// </summary>
    public async Task<DespesasPendentesDoMesParaModelo> ListarDespesasPendentesAsync(int mes, int ano, CancellationToken cancellationToken)
    {
        Result<MesReferencia> mesValido = MesReferencia.Criar(mes, ano);
        if (mesValido.IsFailure)
            return DespesasPendentesDoMesParaModelo.Falha(ErrosParaModelo.Consulta.MesInvalido);

        MesReferencia mesReferencia = mesValido.Value;

        IReadOnlyList<Despesa> despesasMes = await _despesas.ListarDoMesAsync(mesReferencia, cancellationToken);
        IReadOnlyList<Beneficiario> beneficiarios = await _beneficiarios.ListarAsync(cancellationToken);
        Dictionary<IdBeneficiario, Beneficiario> beneficiariosPorId = beneficiarios.ToDictionary(beneficiario => beneficiario.Id);

        return DespesasPendentesDoMesParaModelo.De(
            mesReferencia,
            despesasMes
                .Where(despesa => _visaoConciliacao.DespesaAguardaVinculo(despesa, mesReferencia))
                .Select(despesa => despesa.ParaModelo(beneficiariosPorId[despesa.IdBeneficiario], mesReferencia))
                .ToArray());
    }
}
