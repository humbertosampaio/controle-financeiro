using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.PagamentosFatura;

/// <summary>
/// Todos os pagamentos de fatura de um usuário, e só os dele: o lugar das regras entre eles, uma saída por fatura e uma
/// fatura por saída. Quem precisa deles recebe a coleção, já conferida, em vez de uma lista solta.
/// </summary>
/// <remarks>
/// Que saída pagou um cartão vem dos cartões gravados no pagamento, e nunca do ciclo atual: quando um ciclo corrigido junta
/// na mesma fatura cartões já pagos por saídas diferentes, cada um mantém a sua.
/// </remarks>
public sealed class PagamentosFaturas : ColecaoUsuario<PagamentoFatura, IdPagamentoFatura>
{
    private readonly List<PagamentoFatura> _criados = [];

    /// <summary>Os pagamentos que a coleção criou desde que foi montada, que quem a usa ainda precisa gravar.</summary>
    public IReadOnlyList<PagamentoFatura> Criados => _criados;

    /// <summary>
    /// Confere que os pagamentos são do usuário, que nenhuma saída está em dois e que nenhum cartão está pago duas vezes no
    /// mesmo mês.
    /// </summary>
    /// <param name="pagamentos">Todos os pagamentos de fatura do usuário.</param>
    /// <exception cref="ArgumentException">
    /// Quando um pagamento é de outro usuário, uma saída está em dois ou um cartão se repete no mês: os três são bug de quem
    /// chama.
    /// </exception>
    public PagamentosFaturas(IdUsuario idUsuario, IEnumerable<PagamentoFatura> pagamentos)
        : base(idUsuario, pagamentos, nameof(pagamentos))
    {
        bool existeSaidaRepetida = Itens
            .CountBy(p => p.IdSaida)
            .Any(quantidade => quantidade.Value > 1);

        if (existeSaidaRepetida)
            throw new ArgumentException("Uma saída está em mais de um pagamento de fatura.", nameof(pagamentos));

        bool existeCartaoRepetidoNoMes = Itens
            .SelectMany(p => p.Cartoes)
            .CountBy(cartao => cartao)
            .Any(quantidade => quantidade.Value > 1);

        if (existeCartaoRepetidoNoMes)
            throw new ArgumentException("Um cartão está pago mais de uma vez no mesmo mês de vencimento.", nameof(pagamentos));
    }

    /// <summary>O pagamento feito com a saída; vazio quando ela não pagou fatura.</summary>
    public Maybe<PagamentoFatura> ObterDaSaida(IdTransacao idSaida) => Itens.TryFirst(p => p.IdSaida == idSaida);

    /// <summary>O pagamento que cobre o cartão na fatura que vence no mês; vazio quando ela não foi paga.</summary>
    public Maybe<PagamentoFatura> ObterDoCartao(IdCartao idCartao, MesReferencia mesVencimento) =>
        Itens.TryFirst(p => p.Cobre(idCartao, mesVencimento));

    /// <summary>Verdadeiro quando algum cartão da fatura está pago no mês dela.</summary>
    public bool FaturaEstaPaga(FaturaCartao fatura) => Itens.Any(p => p.CobreAlgumCartao(fatura));

    /// <summary>Falha com <see cref="ErroTransacaoPagouFatura"/> quando a transação é a saída de um pagamento de fatura.</summary>
    internal UnitResult<Erro> ConferirTransacaoSemUso(IdTransacao idTransacao)
    {
        Maybe<PagamentoFatura> pagamentoFatura = ObterDaSaida(idTransacao);
        if (pagamentoFatura.HasValue)
            return new ErroTransacaoPagouFatura(pagamentoFatura.Value.Id);

        return UnitResult.Success<Erro>();
    }

    /// <summary>
    /// Registra que a saída pagou a fatura inteira. Repetir com a mesma saída inclui no pagamento os cartões da fatura que
    /// nenhum pagamento cobre, e não muda nada quando não há o que incluir. Falha com
    /// <see cref="ErroTransacaoPagouOutraFatura"/> quando a saída já pagou outra fatura, e com
    /// <see cref="ErroFaturaPagaPorOutraSaida"/> quando outra saída já pagou esta.
    /// </summary>
    /// <remarks>
    /// Confere só as regras entre os pagamentos. Que a saída é da conta do usuário, com esta data, e pode pagar uma fatura, e
    /// que os cartões são dele, quem chama confere antes.
    /// </remarks>
    /// <param name="data">A data da saída.</param>
    /// <returns>O pagamento da saída, novo (<see cref="Criados"/>) ou já existente.</returns>
    /// <exception cref="ArgumentException">Quando a fatura do pagamento novo não tem cartão: é bug de quem chama.</exception>
    public Result<PagamentoFatura, Erro> Registrar(IdTransacao idSaida, DateOnly data, FaturaCartao fatura)
    {
        UnitResult<Erro> conferencia = ConferirOutraFatura(idSaida, fatura);
        if (conferencia.IsFailure)
            return conferencia.Error;

        Maybe<PagamentoFatura> pagamentoSaida = ObterDaSaida(idSaida);
        if (pagamentoSaida.HasValue)
        {
            pagamentoSaida.Value.IncluirCartoes(ListarCartoesSemPagamento(fatura));
            return pagamentoSaida.Value;
        }

        if (FaturaEstaPaga(fatura))
            return ErroFaturaPagaPorOutraSaida.Instancia;

        PagamentoFatura pagamento = PagamentoFatura.Criar(IdUsuario, idSaida, data, fatura);
        Adicionar(pagamento);
        _criados.Add(pagamento);

        return pagamento;
    }

    /// <summary>
    /// Falha com <see cref="ErroTransacaoPagouOutraFatura"/> quando a saída já pagou uma fatura de outro mês ou sem cartão em
    /// comum com esta.
    /// </summary>
    internal UnitResult<Erro> ConferirOutraFatura(IdTransacao idSaida, FaturaCartao fatura)
    {
        bool pagouOutraFatura = ObterDaSaida(idSaida)
            .Where(pagamento => !pagamento.CobreAlgumCartao(fatura))
            .HasValue;

        return UnitResult.FailureIf<Erro>(pagouOutraFatura, ErroTransacaoPagouOutraFatura.Instancia);
    }

    private IdCartao[] ListarCartoesSemPagamento(FaturaCartao fatura)
    {
        MesReferencia mesVencimento = fatura.Vencimento.Mes;

        return fatura.Cartoes
            .Where(idCartao => ObterDoCartao(idCartao, mesVencimento).HasNoValue)
            .ToArray();
    }
}
