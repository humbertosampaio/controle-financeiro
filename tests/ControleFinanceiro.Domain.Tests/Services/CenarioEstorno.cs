using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Tests.Shared.Transacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

/// <summary>
/// As compras e os estornos importados nas faturas de um cartão, e o <see cref="ConciliacaoEstornosService"/> sobre eles.
/// Com <c>[Frozen] Cartao</c> no teste, as despesas pedidas depois são desse cartão, e a compra as cobra.
/// </summary>
public sealed class CenarioEstorno
{
    private readonly Cartao _cartao;
    private readonly TransacoesDeTeste _transacoes;
    private readonly List<Cartao> _cartoes;
    private readonly List<TransacaoCartao> _importadas = [];

    public IReadOnlyList<TransacaoCartao> Importadas => _importadas;

    public CenarioEstorno(Cartao cartao, TransacoesDeTeste transacoes)
    {
        _cartao = cartao;
        _transacoes = transacoes;
        _cartoes = [cartao];
    }

    public TransacaoCartao Importar(LancamentoCartao linha) => Guardar(_transacoes.DoCartao(_cartao, linha));

    /// <summary>Importa num outro cartão do usuário, que passa a contar com o do cenário.</summary>
    public TransacaoCartao ImportarNoFinal(Cartao cartaoOutroFinal, LancamentoCartao linha)
    {
        _cartoes.Add(cartaoOutroFinal);
        return Guardar(_transacoes.DoCartao(cartaoOutroFinal, linha));
    }

    public TransacaoCartao ImportarNaFaturaSeguinte(LancamentoCartao linha) =>
        Guardar(_transacoes.CopiarParaFaturaSeguinte().DoCartao(_cartao, linha));

    /// <summary>Vincula a compra à despesa, que fica cobrada por ela.</summary>
    /// <returns>A própria compra.</returns>
    public TransacaoCartao Cobrar(Despesa despesa, TransacaoCartao compra)
    {
        VinculoTransacaoService.Vincular(compra, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(_cartao.IdUsuario, _cartoes), refazerVinculoDesfeito: false).Should().Succeed();
        return compra;
    }

    /// <summary>Cobra a despesa pela compra e a devolve pelo estorno integral, na mesma fatura.</summary>
    /// <returns>A compra estornada.</returns>
    public TransacaoCartao CobrarEEstornar(Despesa despesa, LancamentoCartao linha)
    {
        TransacaoCartao compra = Cobrar(despesa, Importar(linha));
        Importar(linha.MontarEstorno());
        Conciliar(despesa).ComCobranca.Should().ContainSingle();

        return compra;
    }

    /// <summary>Concilia tudo o que foi importado até aqui com as despesas.</summary>
    public ConciliacaoEstornos Conciliar(params Despesa[] despesas) =>
        ConciliacaoEstornosService.Conciliar(_cartao.IdUsuario, _importadas, despesas);

    /// <summary>Os estornos sem cobrança da fatura do cartão que trouxe a <paramref name="transacao"/>.</summary>
    public IReadOnlyList<TransacaoCartao> ListarEstornosSemCobrancaNaFaturaDe(TransacaoCartao transacao, params Despesa[] despesas)
    {
        FaturaCartao fatura = FaturaCartao.DoCartao(_cartao.Id, new CartoesUsuario(_cartao.IdUsuario, _cartoes), transacao.MesVencimentoFatura);

        return ConciliacaoEstornosService.ListarEstornosSemCobranca(_cartao.IdUsuario, fatura, _importadas, despesas);
    }

    private TransacaoCartao Guardar(TransacaoCartao transacao)
    {
        _importadas.Add(transacao);
        return transacao;
    }
}
