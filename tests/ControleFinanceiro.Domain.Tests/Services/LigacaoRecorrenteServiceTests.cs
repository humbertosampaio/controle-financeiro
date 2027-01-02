using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Cartoes;

namespace ControleFinanceiro.Domain.Tests.Services;

/// <summary>
/// A ligação das compras em todos os meses com fatura importada. A regra do par sem dúvida, dentro de um mês, está nos
/// <see cref="LigacaoRecorrenteMesTests"/>.
/// </summary>
public sealed class LigacaoRecorrenteServiceTests
{
    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_CompraEmDoisMeses_Deve_LigarADeCadaMes(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.Comprar(100m);
        DespesaAdiada compraMesSeguinte = cenario.ComprarNaFaturaSeguinte(110m);

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar([recorrente], compra, compraMesSeguinte);

        result.Should().BeEquivalentTo([compra, compraMesSeguinte]);
        result.Should().OnlyContain(despesa => despesa.IdDespesaRecorrente == recorrente.Id);
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_MesJaTemDespesaDaRecorrente_Deve_LigarApenasNoOutroMes(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compraPrevista = cenario.ComprarPrevista(recorrente);
        DespesaAdiada compraMesmoMes = cenario.Comprar(100m);
        DespesaAdiada compraMesSeguinte = cenario.ComprarNaFaturaSeguinte(100m);

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar([recorrente], compraPrevista, compraMesmoMes, compraMesSeguinte);

        result.Should().Equal(compraMesSeguinte);
        compraMesmoMes.IdDespesaRecorrente.Should().BeNull();
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_InicioNoSegundoMes_Deve_LigarApenasAPartirDele(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada compraAnteriorInicio = cenario.Comprar(100m);
        DespesaAdiada compraMesInicio = cenario.ComprarNaFaturaSeguinte(100m);
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 0m, (MesInicioRecorrente)compraMesInicio.MesReferencia);

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar([recorrente], compraAnteriorInicio, compraMesInicio);

        result.Should().Equal(compraMesInicio);
        compraAnteriorInicio.IdDespesaRecorrente.Should().BeNull();
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_DuvidaNumMes_Deve_LigarApenasNoOutro(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada[] comprasEmDuvida = [cenario.Comprar(100m), cenario.Comprar(110m)];
        DespesaAdiada compraMesSeguinte = cenario.ComprarNaFaturaSeguinte(100m);

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar([recorrente], [.. comprasEmDuvida, compraMesSeguinte]);

        result.Should().Equal(compraMesSeguinte);
        comprasEmDuvida.Should().OnlyContain(compra => compra.IdDespesaRecorrente == null);
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_CompraServeADuasRecorrentes_Deve_NaoLigar(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaRecorrente recorrenteValorProximo = cenario.CriarRecorrente(valor: 110m, margem: 20m);
        DespesaAdiada compra = cenario.Comprar(105m);

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar([recorrente, recorrenteValorProximo], compra);

        result.Should().BeEmpty();
        compra.IdDespesaRecorrente.Should().BeNull();
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_ChamadaDeNovo_Deve_NaoLigarMaisNada(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.Comprar(100m);
        cenario.Ligar([recorrente], compra).Should().Equal(compra);

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar([recorrente], compra);

        result.Should().BeEmpty();
        compra.IdDespesaRecorrente.Should().Be(recorrente.Id);
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_LigacaoDesfeita_Deve_NaoRefazer(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.Comprar(100m);
        cenario.Ligar([recorrente], compra).Should().Equal(compra);
        compra.DesfazerLigacaoRecorrente().Should().Succeed();

        cenario.Ligar([recorrente], compra).Should().BeEmpty();

        compra.IdDespesaRecorrente.Should().BeNull();
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_RecorrenteSemCartao_Deve_IgnorarARecorrente(CenarioLigacaoRecorrente cenario, Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Pix);
        DespesaRecorrente recorrenteSemCartao = fixture.Create<DespesaRecorrente>();
        DespesaRecorrente recorrenteCredito = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.Comprar(100m);

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar([recorrenteSemCartao, recorrenteCredito], compra);

        result.Should().Equal(compra);
        compra.IdDespesaRecorrente.Should().Be(recorrenteCredito.Id);
    }

    [Theory, DomainAutoData]
    public void LigarCompras_Quando_RecorrenteDeOutroUsuario_Deve_LancarExcecao(Cartao cartao, DespesaRecorrente recorrenteOutroUsuario)
    {
        Action act = () => LigacaoRecorrenteService.LigarCompras(
            cartao.IdUsuario, [recorrenteOutroUsuario], cartao.MontarCartoesUsuario(), adiadas: [], importacoesFaturas: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("recorrentes");
    }

    [Theory, DomainAutoData]
    public void LigarCompras_Quando_CartoesDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, Cartao cartaoOutroUsuario)
    {
        Action act = () => LigacaoRecorrenteService.LigarCompras(
            idUsuario, recorrentes: [], cartaoOutroUsuario.MontarCartoesUsuario(), adiadas: [], importacoesFaturas: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartoesUsuario");
    }

    [Theory, DomainAutoData]
    public void LigarCompras_Quando_DespesaDeOutroUsuario_Deve_LancarExcecao(Cartao cartao, DespesaAdiada despesaOutroUsuario)
    {
        Action act = () => LigacaoRecorrenteService.LigarCompras(
            cartao.IdUsuario, recorrentes: [], cartao.MontarCartoesUsuario(), [despesaOutroUsuario], importacoesFaturas: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("adiadas");
    }

    [Theory, DomainAutoData]
    public void LigarCompras_Quando_ImportacaoDeOutroUsuario_Deve_LancarExcecao(Cartao cartao, ImportacaoFatura importacaoOutroUsuario)
    {
        Action act = () => LigacaoRecorrenteService.LigarCompras(
            cartao.IdUsuario, recorrentes: [], cartao.MontarCartoesUsuario(), adiadas: [], [importacaoOutroUsuario]);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("importacoesFaturas");
    }
}
