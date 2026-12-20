using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;
using SaidaDeTeste = ControleFinanceiro.Domain.Tests.Services.VinculoTransacaoServiceTests.SaidaDeTeste;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class ReaberturaConciliacaoServiceTests
{
    [Theory, UsuarioUnicoAutoData]
    public void Reabrir_Quando_SimplesPagaPelaSaida_Deve_VoltarAPendente(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Pagamento pendente = despesa.Pagamento;
        TransacaoConta saidaConta = transacoes.DaConta(saida.AVista());
        Vincular(saidaConta, despesa, cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []));

        UnitResult<Erro> result = ReaberturaConciliacaoService.Reabrir(despesa, saidaConta);

        result.Should().Succeed();
        despesa.Pagamento.Should().Be(pendente);
        despesa.FoiConciliada.Should().BeFalse();
    }

    [Theory, CompraNoVencimentoAutoData]
    public void Reabrir_Quando_AdiadaCobrada_Deve_TirarACobranca(
        [Frozen] Cartao cartao,
        DespesaAdiada modelo,
        IdDespesaRecorrente idDespesaRecorrente,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra)
    {
        DespesaAdiada despesa = modelo.GeradaPor(idDespesaRecorrente);
        TransacaoCartao transacaoCompra = transacoes.DoCartao(cartao, compra.AVista());
        Vincular(transacaoCompra, despesa, cartao.MontarCartoesUsuario());

        UnitResult<Erro> result = ReaberturaConciliacaoService.Reabrir(despesa, transacaoCompra);

        result.Should().Succeed();
        despesa.Cobranca.Should().BeNull();
        despesa.AguardaVinculo(despesa.MesReferencia).Should().BeTrue();
    }

    [Theory, CompraNoVencimentoAutoData]
    public void Reabrir_Quando_AdiadaPagaPelaFatura_Deve_VoltarAPendenteSemCobranca(
        [Frozen] Cartao cartao,
        DespesaAdiada modelo,
        IdDespesaRecorrente idDespesaRecorrente,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        DespesaAdiada despesa = modelo.GeradaPor(idDespesaRecorrente);
        Pagamento pendente = despesa.Pagamento;
        TransacaoCartao transacaoCompra = transacoes.DoCartao(cartao, compra.AVista());
        Vincular(transacaoCompra, despesa, cartao.MontarCartoesUsuario());
        PagamentoFaturaService
            .Pagar(transacoes.DaConta(pagamento.AVista()), cartao, despesa.MesReferencia, cartao.MontarCartoesUsuario(), [despesa], despesasPagasPelaSaida: [])
            .Should().Succeed();

        UnitResult<Erro> result = ReaberturaConciliacaoService.Reabrir(despesa, transacaoCompra);

        result.Should().Succeed();
        despesa.Cobranca.Should().BeNull();
        despesa.Pagamento.Should().Be(pendente);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Reabrir_Quando_TransacaoNaoEhAConciliada_Deve_LancarExcecao(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida,
        SaidaDeTeste outraSaida)
    {
        Vincular(transacoes.DaConta(saida.AVista()), despesa, cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []));
        TransacaoConta outraSaidaConta = transacoes.DaConta(outraSaida.AVista());

        Action act = () => ReaberturaConciliacaoService.Reabrir(despesa, outraSaidaConta);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transacaoConciliada");
    }

    [Theory, DomainAutoData]
    public void Reabrir_Quando_TransacaoDeOutroUsuario_Deve_LancarExcecao(
        DespesaSimples despesa,
        [Frozen] IdUsuario idOutroUsuario,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DaConta(saida.AVista());
        // O [Frozen] vem depois da despesa: só a transação é do outro usuário.
        transacao.IdUsuario.Should().Be(idOutroUsuario);

        Action act = () => ReaberturaConciliacaoService.Reabrir(despesa, transacao);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transacaoConciliada");
    }

    private static void Vincular(Transacao transacao, Despesa despesa, CartoesUsuario cartoesDoUsuario)
    {
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, cartoesDoUsuario).Should().Succeed();
    }

    /// <summary>Tudo sai na mesma data, para a compra cair no mês de vencimento da adiada.</summary>
    private sealed class CompraNoVencimentoAutoDataAttribute : UsuarioUnicoAutoDataAttribute
    {
        public CompraNoVencimentoAutoDataAttribute()
            : base(fixture => fixture.Freeze<DateOnly>())
        {
        }
    }
}
