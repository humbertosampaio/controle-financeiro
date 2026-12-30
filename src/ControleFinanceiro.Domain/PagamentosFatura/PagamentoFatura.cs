using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.PagamentosFatura;

/// <summary>
/// O fato de que uma saída da conta quitou a fatura de um mês, confirmado pelo usuário. A transação e os cartões são
/// apenas lidos.
/// </summary>
/// <remarks>
/// Guarda os cartões que a fatura tinha ao pagar, e não a fatura, que é calculada pelo ciclo atual: corrigir o ciclo de um
/// cartão não muda que saída pagou a fatura dele.
/// </remarks>
public sealed class PagamentoFatura : AggregateRoot<IdPagamentoFatura>, IPertenceAoUsuario
{
    private readonly List<CartaoFaturaPaga> _cartoes = [];

    public IdUsuario IdUsuario { get; private set; }

    /// <summary>A transação que tirou da conta o dinheiro da fatura.</summary>
    public IdTransacao IdSaida { get; private set; }

    /// <summary>A data da saída.</summary>
    public DateOnly Data { get; private set; }

    /// <summary>Os cartões cobertos pelo pagamento, nunca vazios e todos do mesmo mês de vencimento.</summary>
    public IReadOnlyList<CartaoFaturaPaga> Cartoes => _cartoes.AsReadOnly();

    /// <summary>O mês em que a fatura paga vence, o mesmo de todos os cartões.</summary>
    public MesReferencia MesVencimento => _cartoes[0].MesVencimento;

    private PagamentoFatura()
    {
    }

    private PagamentoFatura(IdPagamentoFatura id, IdUsuario idUsuario, IdTransacao idSaida, DateOnly data, IEnumerable<CartaoFaturaPaga> cartoes)
        : base(id)
    {
        IdUsuario = idUsuario;
        IdSaida = idSaida;
        Data = data;
        _cartoes.AddRange(cartoes);
    }

    /// <summary>O pagamento da fatura inteira: cobre todos os cartões dela, também os que ainda não têm importação.</summary>
    /// <remarks>
    /// Interno pois uma fatura é paga por uma saída só, e uma saída paga uma fatura só: apenas a
    /// <see cref="PagamentosFaturas"/>, que tem todos os pagamentos do usuário, confere isso.
    /// </remarks>
    /// <exception cref="ArgumentException">Quando a fatura não tem cartão: é bug de quem chama.</exception>
    internal static PagamentoFatura Criar(IdUsuario idUsuario, IdTransacao idSaida, DateOnly data, FaturaCartao fatura)
    {
        if (fatura.Cartoes.Count == 0)
            throw new ArgumentException("A fatura não tem cartão.", nameof(fatura));

        MesReferencia mesVencimento = fatura.Vencimento.Mes;
        IEnumerable<CartaoFaturaPaga> cartoes = fatura.Cartoes.Select(idCartao => CartaoFaturaPaga.Criar(idCartao, mesVencimento));

        return new PagamentoFatura(IdPagamentoFatura.FromNewVersion7Guid(), idUsuario, idSaida, data, cartoes);
    }

    /// <summary>Verdadeiro quando o pagamento cobre o cartão na fatura que vence no mês.</summary>
    public bool Cobre(IdCartao idCartao, MesReferencia mesVencimento) =>
        _cartoes.Contains(CartaoFaturaPaga.Criar(idCartao, mesVencimento));

    /// <summary>
    /// Verdadeiro quando o pagamento cobre algum cartão da <paramref name="fatura"/> no mês dela. Os demais podem ter entrado
    /// na fatura depois, ou ter sido pagos por outra saída antes de o ciclo ser corrigido.
    /// </summary>
    public bool CobreAlgumCartao(FaturaCartao fatura)
    {
        MesReferencia mesVencimento = fatura.Vencimento.Mes;
        return fatura.Cartoes.Any(idCartao => Cobre(idCartao, mesVencimento));
    }

    /// <summary>Inclui no pagamento os cartões que entraram na fatura depois dele, no mesmo mês de vencimento.</summary>
    /// <remarks>
    /// Interno pois só a <see cref="PagamentosFaturas"/> confere que nenhum pagamento já cobre os cartões no mês.
    /// </remarks>
    internal void IncluirCartoes(IEnumerable<IdCartao> idsCartoes)
    {
        MesReferencia mesVencimento = MesVencimento;
        _cartoes.AddRange(idsCartoes.Select(idCartao => CartaoFaturaPaga.Criar(idCartao, mesVencimento)));
    }
}
