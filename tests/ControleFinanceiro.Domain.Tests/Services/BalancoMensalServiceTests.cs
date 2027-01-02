using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.Extensions;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Cartoes;
using ControleFinanceiro.Tests.Shared.Despesas;
using ControleFinanceiro.Tests.Shared.PagamentosFatura;
using ControleFinanceiro.Tests.Shared.Transacoes;
using CSharpFunctionalExtensions;
using SaidaConta = ControleFinanceiro.Domain.Tests.PagamentosFatura.PagamentosFaturasTests.SaidaConta;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class BalancoMensalServiceTests
{
    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_SemDespesas_Deve_TerSaldoIgualARendaLiquida(Usuario usuario, MesReferencia mesReferencia)
    {
        BalancoMensal result = BalancoMensalService.Calcular(usuario, usuario.Id.MontarDespesasMes(mesReferencia));

        result.Mes.Should().Be(mesReferencia);
        result.RendaLiquida.Should().Be(usuario.RendaLiquida);
        result.TotalPago.Should().Be(ReaisNaoNegativo.Zero);
        result.TotalPendente.Should().Be(ReaisNaoNegativo.Zero);
        result.SaldoPrevisto.Should().Be(usuario.RendaLiquida);
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_SoDespesasPagas_Deve_SomarOsValoresNoPago(Usuario usuario, Fixture fixture)
    {
        fixture.Inject((Parcela)(3, 10));
        DespesaParcelada[] despesas = fixture.CreateMany<DespesaParcelada>(count: 2).ToArray();
        ParcelaDespesa primeira = despesas[0].Parcelas[0];

        BalancoMensal result = BalancoMensalService.Calcular(usuario, usuario.Id.MontarDespesasMes(primeira.MesReferencia, despesas));

        result.TotalPago.Should().Be(despesas.Sum(d => d.Parcelas[0].ValorVigente));
        result.TotalPendente.Should().Be(ReaisNaoNegativo.Zero);
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_SoDespesasPendentes_Deve_SomarOsValoresNoPendente(Usuario usuario, DespesaSimples[] despesas)
    {
        BalancoMensal result = BalancoMensalService.Calcular(usuario, usuario.Id.MontarDespesasMes(despesas[0].MesReferencia, despesas));

        result.TotalPago.Should().Be(ReaisNaoNegativo.Zero);
        result.TotalPendente.Should().Be(despesas.Sum(d => d.Pagamento.ValorProjetado));
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_ParceladaPagaEPendenteNoMes_Deve_DescontarAsDuasDaRendaLiquida(Usuario usuario, Fixture fixture)
    {
        fixture.Inject((Parcela)(2, 10));
        DespesaParcelada paga = fixture.Create<DespesaParcelada>();
        fixture.Inject((Parcela)(1, 10));
        DespesaParcelada pendente = fixture.Create<DespesaParcelada>();
        ParcelaDespesa parcelaPaga = paga.Parcelas[0];
        ParcelaDespesa parcelaPendente = pendente.Parcelas[0];

        BalancoMensal result = BalancoMensalService.Calcular(usuario, usuario.Id.MontarDespesasMes(parcelaPaga.MesReferencia, paga, pendente));

        result.TotalPago.Should().Be(parcelaPaga.ValorVigente);
        result.TotalPendente.Should().Be(parcelaPendente.ValorVigente);
        result.SaldoPrevisto.Should().Be(usuario.RendaLiquida - parcelaPaga.ValorProjetado - parcelaPendente.ValorProjetado);
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_AdiadaCobradaENaoPaga_Deve_SomarOValorCobradoNoPendente(
        Usuario usuario,
        Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        VinculoTransacaoServiceTests.SaidaDeTeste saida)
    {
        Transacao compra = transacoes.DoCartao(cartao, saida.AVista());
        VinculoTransacaoService.Vincular(compra, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false).Should().Succeed();

        BalancoMensal result = BalancoMensalService.Calcular(usuario, usuario.Id.MontarDespesasMes(despesa.MesReferencia, despesa));

        result.TotalPago.Should().Be(ReaisNaoNegativo.Zero);
        result.TotalPendente.Should().Be(saida.ValorPago);
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_AdiadaCobradaEmFaturaPaga_Deve_SomarOValorCobradoNoPago(
        Usuario usuario,
        Cartao cartao,
        DespesaAdiada despesa,
        CenarioEstorno cenario,
        VinculoTransacaoServiceTests.SaidaDeTeste compra,
        SaidaConta saida)
    {
        cenario.Cobrar(despesa, cenario.Importar(compra.AVista()));
        PagamentosFaturas pagamentosFaturas = cartao.MontarPagamentosFaturas(despesa.MesReferencia, saida.Id, saida.Data);

        BalancoMensal result = BalancoMensalService.Calcular(
            usuario, usuario.Id.MontarDespesasMes(despesa.MesReferencia, pagamentosFaturas, despesa));

        result.TotalPago.Should().Be(compra.ValorPago);
        result.TotalPendente.Should().Be(ReaisNaoNegativo.Zero);
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_DespesaEstornada_Deve_FicarForaDosDoisTotais(
        Usuario usuario,
        DespesaAdiada despesa,
        CenarioEstorno cenario,
        VinculoTransacaoServiceTests.SaidaDeTeste saida)
    {
        cenario.CobrarEEstornar(despesa, saida.AVista());

        BalancoMensal result = BalancoMensalService.Calcular(usuario, usuario.Id.MontarDespesasMes(despesa.MesReferencia, despesa));

        result.TotalPago.Should().Be(ReaisNaoNegativo.Zero);
        result.TotalPendente.Should().Be(ReaisNaoNegativo.Zero);
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_ParcelaCancelada_Deve_FicarForaDosDoisTotais(
        Usuario usuario,
        CenarioEstorno cenario,
        VinculoTransacaoServiceTests.SaidaDeTeste saida,
        Fixture fixture)
    {
        fixture.Inject((Parcela)(1, 10));
        DespesaParcelada despesa = fixture.Create<DespesaParcelada>();
        cenario.CobrarEEstornar(despesa, saida.DaCompra(despesa, numero: 1));
        MesReferencia mesParcelaCancelada = despesa.Parcelas[1].MesReferencia;

        BalancoMensal result = BalancoMensalService.Calcular(usuario, usuario.Id.MontarDespesasMes(mesParcelaCancelada, despesa));

        result.TotalPago.Should().Be(ReaisNaoNegativo.Zero);
        result.TotalPendente.Should().Be(ReaisNaoNegativo.Zero);
    }

    // A despesa vale um real a mais que a renda líquida, em módulo: o saldo fica negativo qualquer que seja a renda gerada.
    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_DespesasPassamDaRendaLiquida_Deve_TerSaldoNegativo(Usuario usuario, Fixture fixture)
    {
        fixture.Inject((ReaisNaoNegativo)(decimal.Abs(usuario.RendaLiquida) + 1m));
        DespesaSimples despesa = fixture.Create<DespesaSimples>();

        BalancoMensal result = BalancoMensalService.Calcular(usuario, usuario.Id.MontarDespesasMes(despesa.MesReferencia, despesa));

        result.SaldoPrevisto.Value.Should().BeNegative();
    }

    [Theory, DomainAutoData]
    public void Calcular_Quando_DespesaDeOutroUsuario_Deve_LancarExcecao(Usuario usuario, DespesaSimples despesaDeOutroUsuario)
    {
        DespesasMes despesasMes = despesaDeOutroUsuario.IdUsuario.MontarDespesasMes(despesaDeOutroUsuario.MesReferencia, despesaDeOutroUsuario);

        Action act = () => BalancoMensalService.Calcular(usuario, despesasMes);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("despesasMes");
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_ProjetadaAConferir_Deve_FicarForaDosDoisTotais(
        Usuario usuario,
        Cartao cartao,
        ImportacaoFatura importacao,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Credito);
        DespesasMes despesasMes = ProjecaoDespesasRecorrentesService.ProjetarMes(
            usuario.Id,
            [fixture.Create<DespesaRecorrente>()],
            cartao.MontarCartoesUsuario(),
            gravadasMes: [],
            [importacao],
            new PagamentosFaturas(usuario.Id, pagamentos: []),
            importacao.MesVencimento);
        despesasMes.Should().ContainSingle().Which.Situacao.Should().Be(SituacaoDespesaMes.AConferir);

        BalancoMensal result = BalancoMensalService.Calcular(usuario, despesasMes);

        result.TotalPago.Should().Be(ReaisNaoNegativo.Zero);
        result.TotalPendente.Should().Be(ReaisNaoNegativo.Zero);
    }

    /// <summary>
    /// As despesas saem do usuário pedido no teste e caem no mesmo mês: as simples na mesma data, e as parceladas na
    /// mesma compra do mesmo cartão.
    /// </summary>
    private sealed class DespesasDoUsuarioAutoDataAttribute : DomainAutoDataAttribute
    {
        public DespesasDoUsuarioAutoDataAttribute()
            : base(fixture =>
            {
                fixture.Inject(fixture.Freeze<Usuario>().Id);
                fixture.Freeze<Cartao>();
                fixture.Freeze<DateOnly>();
            })
        {
        }
    }
}
