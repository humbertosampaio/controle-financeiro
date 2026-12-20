using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Registra a importação do extrato da conta ou da fatura do cartão. O usuário e a conta ou o cartão saem do
/// próprio agregado, para a importação nunca ficar com o dono de um e o id de outro.
/// </summary>
public static class ImportacaoFactory
{
    /// <param name="lidas">Quantos lançamentos o extrato trazia.</param>
    public static ImportacaoExtrato Registrar(
        ContaBancaria conta,
        Periodo periodo,
        int lidas,
        DateTimeOffset importadaEm)
    {
        return ImportacaoExtrato.Registrar(conta.IdUsuario, conta.Id, periodo, lidas, importadaEm);
    }

    /// <summary>
    /// Registra a importação da fatura do <paramref name="cartao"/>, depois de conferir pela
    /// <see cref="ConferirVencimentoFatura"/> que a fatura não foi importada com outro vencimento no mesmo mês.
    /// </summary>
    /// <param name="cartoesUsuario">Todos os cartões do usuário, e só os dele.</param>
    /// <param name="importacoesFaturaMes">As importações de fatura do usuário com vencimento no mês do <paramref name="vencimento"/>.</param>
    /// <param name="vencimento">O vencimento da fatura importada.</param>
    /// <param name="lidas">Quantos lançamentos a fatura do cartão trazia.</param>
    /// <param name="pagamentosAnteriores">
    /// Os pagamentos da fatura anterior que a fatura traz, só na importação do principal vigente, e vazio nas dos demais
    /// cartões.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Quando um cartão ou uma importação é de outro usuário, ou quando há pagamento e o cartão não é o principal.
    /// </exception>
    public static Result<ImportacaoFatura, Erro> Registrar(
        Cartao cartao,
        IReadOnlyCollection<Cartao> cartoesUsuario,
        IReadOnlyCollection<ImportacaoFatura> importacoesFaturaMes,
        Periodo periodo,
        VencimentoFatura vencimento,
        int lidas,
        IReadOnlyCollection<PagamentoFaturaAnterior> pagamentosAnteriores,
        DateTimeOffset importadaEm)
    {
        if (pagamentosAnteriores.Count > 0 && cartao.Papel != PapelCartao.Principal)
            throw new ArgumentException("O pagamento da fatura anterior é só do cartão principal.", nameof(pagamentosAnteriores));

        return ConferirVencimentoFatura(cartao.IdUsuario, cartao.Banco, vencimento, cartoesFatura: [cartao], cartoesUsuario, importacoesFaturaMes)
            .Map(() => ImportacaoFatura.Registrar(
                cartao.IdUsuario,
                cartao.Id,
                periodo,
                vencimento,
                lidas,
                pagamentosAnteriores,
                importadaEm));
    }

    /// <summary>
    /// Confere que a fatura tem um vencimento só: falha com <see cref="ErroFaturaJaImportadaComOutroVencimento"/> quando um
    /// cartão da mesma fatura (<see cref="Cartao.EhDaMesmaFaturaQue"/>) de algum dos <paramref name="cartoesFatura"/> já
    /// tem uma importação com vencimento no mesmo mês, mas em outra data. O mês é conferido de novo aqui, sem confiar no
    /// filtro de quem montou a lista.
    /// </summary>
    /// <remarks>
    /// Sem índice único: a regra depende do ciclo atual dos cartões, que não é coluna da importação, e duas importações
    /// ao mesmo tempo podem passar.
    /// </remarks>
    /// <param name="banco">O banco da fatura.</param>
    /// <param name="cartoesFatura">Os cartões dos finais da fatura.</param>
    /// <param name="cartoesUsuario">Todos os cartões do usuário, e só os dele.</param>
    /// <param name="importacoesFaturaMes">As importações de fatura do usuário com vencimento no mês do <paramref name="vencimento"/>.</param>
    /// <exception cref="ArgumentException">Quando um cartão ou uma importação é de outro usuário.</exception>
    public static UnitResult<Erro> ConferirVencimentoFatura(
        IdUsuario idUsuario,
        Banco banco,
        VencimentoFatura vencimento,
        IReadOnlyCollection<Cartao> cartoesFatura,
        IReadOnlyCollection<Cartao> cartoesUsuario,
        IReadOnlyCollection<ImportacaoFatura> importacoesFaturaMes)
    {
        cartoesFatura.ConferirDono(idUsuario, nameof(cartoesFatura));
        cartoesUsuario.ConferirDono(idUsuario, nameof(cartoesUsuario));
        importacoesFaturaMes.ConferirDono(idUsuario, nameof(importacoesFaturaMes));

        FaturaCartao fatura = FaturaCartao.Importada(banco, cartoesFatura, cartoesUsuario, vencimento);

        return UnitResult.FailureIf<Erro>(
            importacoesFaturaMes.Any(i => i.TemOutroVencimentoNoMesmoMes(fatura)),
            ErroFaturaJaImportadaComOutroVencimento.Instancia);
    }
}
