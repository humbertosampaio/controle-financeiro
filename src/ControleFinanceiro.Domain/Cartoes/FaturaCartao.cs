using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.Extensions;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Cartoes;

/// <summary>
/// A fatura de um mês de vencimento: os cartões que saem nela, pela regra do <see cref="Cartao.EhDaMesmaFaturaQue"/>,
/// como os finais do C6, o banco e o vencimento, que são os mesmos para todos eles. Existe também sem importação, com o
/// vencimento projetado, e não traz lançamentos: quem os traz é a <see cref="FaturaOpenFinance"/>, lida da fonte.
/// </summary>
public sealed class FaturaCartao : ValueObject
{
    private readonly IReadOnlySet<IdCartao> _cartoes;

    public IReadOnlyCollection<IdCartao> Cartoes => _cartoes;
    public Banco Banco { get; }
    public VencimentoFatura Vencimento { get; }

    private FaturaCartao(IReadOnlySet<IdCartao> cartoes, Banco banco, VencimentoFatura vencimento)
    {
        _cartoes = cartoes;
        Banco = banco;
        Vencimento = vencimento;
    }

    /// <summary>
    /// A fatura do cartão de id informado no mês, com os cartões do usuário que constam nela e o vencimento projetado pelo
    /// dia do cartão. O banco e o vencimento são os do cartão, pela regra do <see cref="Cartao.EhDaMesmaFaturaQue"/>.
    /// </summary>
    /// <exception cref="ArgumentException">Quando o cartão não está na lista: é bug de quem chama.</exception>
    public static FaturaCartao DoCartao(IdCartao idCartao, CartoesUsuario cartoesUsuario, MesReferencia mesVencimento)
    {
        Cartao cartao = CartaoComId(idCartao, cartoesUsuario);
        return Agrupar(cartao.Banco, [cartao], cartoesUsuario, cartao.ObterVencimentoNoMes(mesVencimento));
    }

    /// <summary>
    /// A fatura importada: os <paramref name="cartoesFatura"/>, os cartões do usuário que saem na mesma fatura que algum
    /// deles e o vencimento exato que a fatura traz, e não o projetado pelo ciclo.
    /// </summary>
    /// <param name="banco">O banco da fatura, mesmo quando nenhum final tem cartão.</param>
    /// <exception cref="ArgumentException">Quando um cartão da fatura é de outro banco: é bug de quem chama.</exception>
    public static FaturaCartao Importada(
        Banco banco,
        IReadOnlyCollection<Cartao> cartoesFatura,
        CartoesUsuario cartoesUsuario,
        VencimentoFatura vencimento)
    {
        if (cartoesFatura.Any(c => c.Banco != banco))
            throw new ArgumentException("A lista traz um cartão de outro banco.", nameof(cartoesFatura));

        return Agrupar(banco, cartoesFatura, cartoesUsuario, vencimento);
    }

    /// <summary>As faturas do usuário que vencem no mês, uma por grupo de cartões da mesma fatura, com o vencimento projetado.</summary>
    public static IReadOnlyList<FaturaCartao> TodasVencendoEm(CartoesUsuario cartoesUsuario, MesReferencia mesVencimento)
    {
        return cartoesUsuario
            .Select(cartao => DoCartao(cartao.Id, cartoesUsuario, mesVencimento))
            .Distinct()
            .ToList();
    }

    public bool Contem(IdCartao idCartao) => _cartoes.Contains(idCartao);

    /// <summary>
    /// Se alguma das <paramref name="importacoes"/> trouxe a fatura do mês de vencimento desta, por qualquer cartão dela, mesmo
    /// com o vencimento noutro dia (<see cref="ImportacaoFatura.VencimentoImportado"/>). A pergunta sobre o vencimento exato é
    /// a <see cref="ImportacaoFaturaExtensions.TrouxeramFatura"/>.
    /// </summary>
    public bool FoiImportadaNoMes(IEnumerable<ImportacaoFatura> importacoes) =>
        importacoes.Any(importacao => importacao.VencimentoImportado(this).HasValue);

    /// <summary>
    /// O total da fatura nas <paramref name="transacoes"/>: a soma das que a compõem
    /// (<see cref="TransacaoCartao.CompoeTotalFatura"/>), com o sinal invertido. Positivo quando a fatura cobra, negativo
    /// quando os estornos passam das compras e zero sem transação dela.
    /// </summary>
    public Reais CalcularTotal(IEnumerable<TransacaoCartao> transacoes)
    {
        Reais soma = transacoes
            .Where(transacao => transacao.CompoeTotalFatura(this))
            .Sum(transacao => transacao.Valor);

        return soma * -1;
    }

    /// <summary>As <paramref name="referencias"/> e os cartões do usuário que constam na mesma fatura que alguma delas.</summary>
    private static FaturaCartao Agrupar(
        Banco banco,
        IReadOnlyCollection<Cartao> referencias,
        CartoesUsuario cartoesUsuario,
        VencimentoFatura vencimento)
    {
        HashSet<IdCartao> cartoes = cartoesUsuario
            .Where(c => referencias.Any(c.EhDaMesmaFaturaQue))
            .Concat(referencias)
            .Select(c => c.Id)
            .ToHashSet();

        return new FaturaCartao(cartoes, banco, vencimento);
    }

    private static Cartao CartaoComId(IdCartao idCartao, CartoesUsuario cartoesUsuario)
    {
        return cartoesUsuario.Obter(idCartao)
            .GetValueOrThrow(new ArgumentException("O cartão não está na lista.", nameof(cartoesUsuario)));
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Banco;
        yield return Vencimento;

        foreach (IdCartao idCartao in _cartoes.Order())
            yield return idCartao;
    }
}
