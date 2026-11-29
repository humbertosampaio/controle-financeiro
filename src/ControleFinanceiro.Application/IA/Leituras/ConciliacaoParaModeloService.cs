using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.IA.Leituras;

/// <summary>
/// As leituras de que a conciliação precisa, já como tipos de saída: as saídas do mês ainda sem vínculo. Os repositórios
/// enxergam só o usuário atual. O mês vem do modelo e pode ser inválido: a falha volta no envelope, com mensagem fixa.
/// </summary>
public sealed class ConciliacaoParaModeloService
{
    private readonly ITransacaoRepository _transacoes;
    private readonly IDespesaRepository _despesas;

    public ConciliacaoParaModeloService(ITransacaoRepository transacoes, IDespesaRepository despesas)
    {
        _transacoes = transacoes;
        _despesas = despesas;
    }

    /// <summary>As saídas do mês, da conta e do cartão, que nenhuma despesa pagou nem cobrou. Entradas ficam de fora.</summary>
    public async Task<TransacoesDoMesParaModelo> ListarTransacoesSemVinculoAsync(int ano, int mes, CancellationToken cancellationToken)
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
                .Where(saida => !despesasQueUsam.Any(despesa => despesa.UsaTransacao(saida.Id)))
                .Select(saida => saida.ParaModelo())
                .ToArray());
    }
}
