using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Lista as compras que o <see cref="LigacaoRecorrenteService"/> deixou em dúvida para uma recorrente e liga a ela a que o
/// usuário confirmou. A margem de valor e as outras compras do mês não contam: elas só servem para ligar sem perguntar.
/// </summary>
public static class ConfirmacaoLigacaoRecorrenteService
{
    /// <summary>
    /// Liga a despesa à recorrente, também quando o usuário já tinha desfeito a ligação dela. Na falha, nada muda:
    /// <see cref="ErroCompraIncompativelComRecorrente"/>, <see cref="ErroDespesaJaTemRecorrente"/>,
    /// <see cref="ErroCompraAnteriorInicioRecorrente"/> ou <see cref="ErroRecorrenteJaTemDespesaMes"/>.
    /// </summary>
    /// <param name="cartoesUsuario">Todos os cartões do usuário, entre eles o da recorrente no crédito.</param>
    /// <param name="despesasGravadas">Todas as despesas gravadas da recorrente, e só as dela.</param>
    /// <exception cref="ArgumentException">
    /// Quando a despesa ou os cartões são de outro usuário, a lista traz uma despesa que não é da recorrente ou o cartão dela não
    /// está entre os do usuário: é bug de quem chama.
    /// </exception>
    public static UnitResult<Erro> Confirmar(
        Despesa despesa,
        DespesaRecorrente recorrente,
        CartoesUsuario cartoesUsuario,
        IReadOnlyCollection<DespesaInteira> despesasGravadas)
    {
        despesa.ConferirDono(recorrente.IdUsuario, nameof(despesa));
        cartoesUsuario.ConferirDono(recorrente.IdUsuario, nameof(cartoesUsuario));
        despesasGravadas.ConferirRecorrente(recorrente, nameof(despesasGravadas));

        if (despesa is not DespesaAdiada compra || recorrente.IdCartao is not IdCartao idCartao)
            return ErroCompraIncompativelComRecorrente.Instancia;

        FaturaCartao fatura = FaturaCartao.DoCartao(idCartao, cartoesUsuario, compra.MesReferencia);
        UnitResult<Erro> conferencia = compra
            .ConferirLigacao(fatura, recorrente.IdBeneficiario)
            .Bind(() => recorrente.ConferirVigenciaEm(compra.MesReferencia));
        if (conferencia.IsFailure)
            return conferencia;

        if (despesasGravadas.Any(gravada => gravada.MesReferencia == compra.MesReferencia))
            return new ErroRecorrenteJaTemDespesaMes(compra.MesReferencia);

        compra.ConfirmarLigacaoRecorrente(recorrente.Id, recorrente.IdCategoria);
        return UnitResult.Success<Erro>();
    }

    /// <summary>
    /// As compras que podem ser da recorrente, mesmo fora da margem de valor dela, em cada mês em que ela já é vigente e ainda não
    /// tem despesa gravada, por mês e data. A que teve a ligação desfeita fica de fora, e a recorrente sem cartão não tem nenhuma.
    /// </summary>
    /// <param name="cartoesUsuario">Todos os cartões do usuário, entre eles o da recorrente no crédito.</param>
    /// <param name="adiadas">Todas as despesas adiadas do usuário: sem as da recorrente, o mês que já tem despesa apareceria.</param>
    /// <exception cref="ArgumentException">
    /// Quando os cartões ou uma das despesas são de outro usuário ou o cartão da recorrente não está entre os do usuário: é bug
    /// de quem chama.
    /// </exception>
    public static IReadOnlyList<DespesaAdiada> ListarComprasCandidatas(
        DespesaRecorrente recorrente,
        CartoesUsuario cartoesUsuario,
        IReadOnlyCollection<DespesaAdiada> adiadas)
    {
        cartoesUsuario.ConferirDono(recorrente.IdUsuario, nameof(cartoesUsuario));
        adiadas.ConferirDono(recorrente.IdUsuario, nameof(adiadas));

        if (recorrente.IdCartao is null)
            return [];

        return adiadas
            .GroupBy(despesa => despesa.MesReferencia)
            .Where(adiadasMes => ProjecaoDespesasRecorrentesService.ListarVigentesSemDespesa([recorrente], adiadasMes, adiadasMes.Key).Any())
            .SelectMany(adiadasMes => LigacaoRecorrenteService.ListarCandidatas(recorrente, cartoesUsuario, adiadasMes, adiadasMes.Key))
            .OrderBy(compra => compra.MesReferencia)
            .ThenBy(compra => compra.DataOcorrencia)
            .ToArray();
    }
}
