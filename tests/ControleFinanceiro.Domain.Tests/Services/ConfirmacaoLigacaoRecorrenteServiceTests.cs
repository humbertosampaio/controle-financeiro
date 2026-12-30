using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;
using SaidaDeTeste = ControleFinanceiro.Domain.Tests.Services.VinculoTransacaoServiceTests.SaidaDeTeste;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class ConfirmacaoLigacaoRecorrenteServiceTests
{
    [Theory, CreditoAutoData]
    public void Confirmar_Quando_DuasComprasDentroDaMargem_Deve_LigarApenasAEscolhida(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compraEscolhida = cenario.Comprar(100m);
        DespesaAdiada outraCompra = cenario.Comprar(110m);
        cenario.Ligar([recorrente], compraEscolhida, outraCompra).Should().BeEmpty();

        UnitResult<Erro> result = cenario.Confirmar(compraEscolhida, recorrente);

        DeveLigar(result, compraEscolhida, recorrente);
        outraCompra.IdDespesaRecorrente.Should().BeNull();
    }

    [Theory, CreditoAutoData]
    public void Confirmar_Quando_CompraServeADuasRecorrentes_Deve_LigarAEscolhida(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrenteEscolhida = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaRecorrente outraRecorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.Comprar(100m);
        cenario.Ligar([recorrenteEscolhida, outraRecorrente], compra).Should().BeEmpty();

        UnitResult<Erro> result = cenario.Confirmar(compra, recorrenteEscolhida);

        DeveLigar(result, compra, recorrenteEscolhida);
    }

    [Theory, CreditoAutoData]
    public void Confirmar_Quando_ValorForaDaMargem_Deve_Ligar(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.Comprar(200m);

        UnitResult<Erro> result = cenario.Confirmar(compra, recorrente);

        DeveLigar(result, compra, recorrente);
    }

    [Theory, CreditoAutoData]
    public void Confirmar_Quando_CompraNoutroFinalDaMesmaFatura_Deve_Ligar(
        Cartao cartao,
        SufixoCartao outroSufixo,
        CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.ComprarNoCartao(cartao.OutroFinal(outroSufixo), valor: 100m);

        UnitResult<Erro> result = cenario.Confirmar(compra, recorrente);

        DeveLigar(result, compra, recorrente);
    }

    [Theory, CreditoAutoData]
    public void Confirmar_Quando_CompraJaPagaPelaFatura_Deve_LigarMantendoOPagamento(
        CenarioLigacaoRecorrente cenario,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.Comprar(100m);
        cenario.PagarFatura(compra, transacoes.DaConta(saida.AVista()));
        Pagamento pagamento = compra.Pagamento;

        UnitResult<Erro> result = cenario.Confirmar(compra, recorrente);

        DeveLigar(result, compra, recorrente);
        pagamento.FoiPagoPorTransacao.Should().BeTrue();
        compra.Pagamento.Should().Be(pagamento);
    }

    [Theory, CreditoAutoData]
    public void Confirmar_Quando_LigacaoDesfeita_Deve_LigarDeNovo(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.ComprarELigar(100m);
        compra.DesfazerLigacaoRecorrente().Should().Succeed();

        UnitResult<Erro> result = cenario.Confirmar(compra, recorrente);

        DeveLigar(result, compra, recorrente);
    }

    [Theory, CreditoAutoData]
    public void Confirmar_Quando_CompraNoMesDoInicio_Deve_Ligar(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada compra = cenario.Comprar(100m);
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m, (MesInicioRecorrente)compra.MesReferencia);

        UnitResult<Erro> result = cenario.Confirmar(compra, recorrente);

        DeveLigar(result, compra, recorrente);
    }

    [Theory, CreditoAutoData]
    public void Confirmar_Quando_RecorrenteTemDespesaApenasEmOutroMes_Deve_Ligar(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.Comprar(100m);
        DespesaAdiada compraMesSeguinte = cenario.ComprarNaFaturaSeguinte(100m);
        cenario.Confirmar(compra, recorrente).Should().Succeed();

        UnitResult<Erro> result = cenario.Confirmar(compraMesSeguinte, recorrente, compra);

        DeveLigar(result, compraMesSeguinte, recorrente);
    }

    [Theory, CreditoAutoData]
    public void Confirmar_Quando_CompraComOutraCategoria_Deve_AssumirADaRecorrenteMantendoOResto(
        CenarioLigacaoRecorrente cenario,
        CategoriaDespesa categoriaAnterior)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.Comprar(100m);
        AlteracaoCategoriaDespesaService.Alterar(compra, categoriaAnterior).Should().Succeed();
        TextoObrigatorio descricao = compra.Descricao;
        Cobranca cobranca = compra.Cobranca!;

        cenario.Confirmar(compra, recorrente).Should().Succeed();

        compra.IdCategoria.Should().Be(recorrente.IdCategoria);
        compra.Descricao.Should().Be(descricao);
        compra.Cobranca.Should().Be(cobranca);
    }

    [Theory, CreditoAutoData]
    public void Confirmar_Deve_DeixarACompraForaDaConciliacao(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.Comprar(100m);

        cenario.Confirmar(compra, recorrente).Should().Succeed();

        compra.PassaPelaConciliacao.Should().BeFalse();
    }

    [Theory, CreditoAutoData]
    public void Confirmar_Deve_ContarACompraUmaVezNoBalancoNoLugarDaPrevista(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.Comprar(200m);
        cenario.Projetar([recorrente], compra).Should().HaveCount(2, "a prevista ainda aparece ao lado da compra");

        cenario.Confirmar(compra, recorrente).Should().Succeed();

        DespesasMes despesasMes = cenario.Projetar([recorrente], compra);
        despesasMes.Should().ContainSingle();
        despesasMes.ListarDoBalanco().Select(d => d.Despesa).Should().Equal(compra);
    }

    [Theory, CreditoAutoData]
    public void Confirmar_Quando_JaLigadaAMesmaRecorrente_Deve_Falhar(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.Comprar(100m);
        cenario.Confirmar(compra, recorrente).Should().Succeed();

        DeveFalharSemMudar<ErroDespesaJaTemRecorrente>(cenario, compra, recorrente, compra);
    }

    [Theory, CreditoAutoData]
    public void Confirmar_Quando_LigadaAOutraRecorrente_Deve_Falhar(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.ComprarELigar(100m);

        DeveFalharSemMudar<ErroDespesaJaTemRecorrente>(cenario, compra, recorrente);
    }

    [Theory, CreditoAutoData]
    public void Confirmar_Quando_NascidaDeOutraRecorrente_Deve_Falhar(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.ComprarPrevista(cenario.CriarRecorrente(valor: 100m, margem: 20m));

        DeveFalharSemMudar<ErroDespesaJaTemRecorrente>(cenario, compra, recorrente);
    }

    [Theory, CreditoAutoData]
    public void Confirmar_Quando_RecorrenteJaTemOutraCompraNoMes_Deve_Falhar(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compraLigada = cenario.Comprar(100m);
        DespesaAdiada compra = cenario.Comprar(110m);
        cenario.Confirmar(compraLigada, recorrente).Should().Succeed();

        DeveFalharSemMudar<ErroRecorrenteJaTemDespesaMes>(cenario, compra, recorrente, compraLigada)
            .Mes.Should().Be(compra.MesReferencia);
    }

    [Theory, CreditoAutoData]
    public void Confirmar_Quando_PrevistaGravadaSemCobrancaNoMes_Deve_Falhar(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada prevista = cenario.Prever(100m).PrevistaPor(recorrente.Id);
        DespesaAdiada compra = cenario.Comprar(100m);

        DeveFalharSemMudar<ErroRecorrenteJaTemDespesaMes>(cenario, compra, recorrente, prevista)
            .Mes.Should().Be(compra.MesReferencia);
    }

    [Theory, CreditoAutoData]
    public void Confirmar_Quando_CompraAnteriorAoInicio_Deve_Falhar(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada compra = cenario.Comprar(100m);
        MesInicioRecorrente mesSeguinte = (MesInicioRecorrente)compra.MesReferencia.Posterior();
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m, mesSeguinte);

        DeveFalharSemMudar<ErroCompraAnteriorInicioRecorrente>(cenario, compra, recorrente)
            .MesInicio.Should().Be(mesSeguinte);
    }

    [Theory, CreditoAutoData]
    public void Confirmar_Quando_DespesaSemCobranca_Deve_Falhar(CenarioLigacaoRecorrente cenario) =>
        DeveSerIncompativel(cenario, cenario.Prever(100m));

    [Theory, CreditoAutoData]
    public void Confirmar_Quando_CompraEstornada_Deve_Falhar(CenarioLigacaoRecorrente cenario) =>
        DeveSerIncompativel(cenario, cenario.ComprarEEstornar(100m));

    [Theory, CreditoAutoData]
    public void Confirmar_Quando_CompraDeOutroBeneficiario_Deve_Falhar(CenarioLigacaoRecorrente cenario, IdBeneficiario idOutroBeneficiario) =>
        DeveSerIncompativel(cenario, cenario.Comprar(valor: 100m, idOutroBeneficiario));

    [Theory, CreditoAutoData]
    public void Confirmar_Quando_CompraNoCartaoDeOutroBanco_Deve_Falhar(Cartao cartao, CenarioLigacaoRecorrente cenario) =>
        DeveSerIncompativel(cenario, cenario.ComprarNoCartao(cartao.EmOutroBanco(), valor: 100m));

    [Theory, CreditoAutoData]
    public void Confirmar_Quando_DespesaParcelada_Deve_Falhar(CenarioLigacaoRecorrente cenario, DespesaParcelada parcelada)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);

        UnitResult<Erro> result = cenario.Confirmar(parcelada, recorrente);

        result.Should().Fail().Which.Should().BeOfType<ErroCompraIncompativelComRecorrente>();
    }

    [Theory, CreditoAutoData]
    public void Confirmar_Quando_RecorrenteSemCartao_Deve_Falhar(CenarioLigacaoRecorrente cenario, Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Pix);
        DespesaRecorrente recorrenteSemCartao = fixture.Create<DespesaRecorrente>();
        DespesaAdiada compra = cenario.Comprar(100m);

        DeveFalharSemMudar<ErroCompraIncompativelComRecorrente>(cenario, compra, recorrenteSemCartao);
    }

    [Theory, CreditoAutoData]
    public void Confirmar_Quando_DespesaDeOutraRecorrenteNaLista_Deve_LancarExcecao(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compraOutraRecorrente = cenario.ComprarELigar(100m);
        DespesaAdiada compra = cenario.Comprar(100m);

        Action act = () => cenario.Confirmar(compra, recorrente, compraOutraRecorrente);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("despesasGravadas")
            .WithMessage("A lista traz uma despesa que não é da recorrente.*");
    }

    [Theory, DomainAutoData]
    public void Confirmar_Quando_DespesaDeOutroUsuario_Deve_LancarExcecao(DespesaAdiada despesaOutroUsuario, DespesaRecorrente recorrente, Cartao cartao)
    {
        Action act = () => ConfirmacaoLigacaoRecorrenteService.Confirmar(
            despesaOutroUsuario, recorrente, cartao.MontarCartoesUsuario(), despesasGravadas: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("despesa");
    }

    [Theory, DomainAutoData]
    public void Confirmar_Quando_CartoesDeOutroUsuario_Deve_LancarExcecao(Cartao cartaoOutroUsuario, Fixture fixture)
    {
        fixture.Freeze<IdUsuario>();
        DespesaRecorrente recorrente = fixture.Create<DespesaRecorrente>();
        DespesaAdiada despesa = fixture.Create<DespesaAdiada>();

        Action act = () => ConfirmacaoLigacaoRecorrenteService.Confirmar(
            despesa, recorrente, cartaoOutroUsuario.MontarCartoesUsuario(), despesasGravadas: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartoesUsuario");
    }

    [Theory, CreditoAutoData]
    public void ListarComprasCandidatas_Quando_ComprasEmDoisMeses_Deve_OrdenarPorMesEData(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compraMesSeguinte = cenario.ComprarNaFaturaSeguinte(100m);
        DespesaAdiada compraForaMargem = cenario.Comprar(200m);
        DespesaAdiada compraAnterior = cenario.ComprarAntes(dias: 1, valor: 100m);

        cenario.ListarComprasCandidatas(recorrente, compraMesSeguinte, compraForaMargem, compraAnterior)
            .Should().Equal(compraAnterior, compraForaMargem, compraMesSeguinte);
    }

    [Theory, CreditoAutoData]
    public void ListarComprasCandidatas_Quando_CompraAnteriorAoInicio_Deve_TrazerApenasDesdeOMesDoInicio(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada compraAnteriorInicio = cenario.Comprar(100m);
        DespesaAdiada compraMesInicio = cenario.ComprarNaFaturaSeguinte(100m);
        DespesaRecorrente recorrente = cenario.CriarRecorrente(
            valor: 100m,
            margem: 20m,
            (MesInicioRecorrente)compraMesInicio.MesReferencia);

        cenario.ListarComprasCandidatas(recorrente, compraAnteriorInicio, compraMesInicio).Should().Equal(compraMesInicio);
    }

    [Theory, CreditoAutoData]
    public void ListarComprasCandidatas_Quando_MesJaTemCompraLigada_Deve_OmitirOMes(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compraLigada = cenario.Comprar(100m);
        DespesaAdiada outraCompra = cenario.Comprar(110m);
        DespesaAdiada compraMesSeguinte = cenario.ComprarNaFaturaSeguinte(100m);
        cenario.Confirmar(compraLigada, recorrente).Should().Succeed();

        cenario.ListarComprasCandidatas(recorrente, compraLigada, outraCompra, compraMesSeguinte).Should().Equal(compraMesSeguinte);
    }

    [Theory, CreditoAutoData]
    public void ListarComprasCandidatas_Quando_PrevistaGravadaSemCobrancaNoMes_Deve_OmitirOMes(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada prevista = cenario.Prever(100m).PrevistaPor(recorrente.Id);
        DespesaAdiada compra = cenario.Comprar(100m);
        DespesaAdiada compraMesSeguinte = cenario.ComprarNaFaturaSeguinte(100m);

        cenario.ListarComprasCandidatas(recorrente, prevista, compra, compraMesSeguinte).Should().Equal(compraMesSeguinte);
    }

    [Theory, CreditoAutoData]
    public void ListarComprasCandidatas_Quando_LigacaoDesfeita_Deve_OmitirACompra(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compraDesfeita = cenario.ComprarELigar(100m);
        compraDesfeita.DesfazerLigacaoRecorrente().Should().Succeed();
        DespesaAdiada compra = cenario.Comprar(100m);

        cenario.ListarComprasCandidatas(recorrente, compraDesfeita, compra).Should().Equal(compra);
    }

    [Theory, CreditoAutoData]
    public void ListarComprasCandidatas_Quando_CompraNaoPodeSerLigada_Deve_OmitirACompra(
        CenarioLigacaoRecorrente cenario,
        Cartao cartao,
        IdBeneficiario idOutroBeneficiario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compraEstornada = cenario.ComprarEEstornar(100m);
        DespesaAdiada compra = cenario.Comprar(100m);

        cenario
            .ListarComprasCandidatas(
                recorrente,
                cenario.Prever(100m),
                compraEstornada,
                cenario.Comprar(valor: 100m, idOutroBeneficiario),
                cenario.ComprarNoCartao(cartao.EmOutroBanco(), valor: 100m),
                cenario.ComprarELigar(100m),
                compra)
            .Should().Equal(compra);
    }

    [Theory, CreditoAutoData]
    public void ListarComprasCandidatas_Quando_RecorrenteSemCartao_Deve_DevolverVazio(CenarioLigacaoRecorrente cenario, Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Pix);
        DespesaRecorrente recorrenteSemCartao = fixture.Create<DespesaRecorrente>();

        cenario.ListarComprasCandidatas(recorrenteSemCartao, cenario.Comprar(100m)).Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void ListarComprasCandidatas_Quando_CartoesDeOutroUsuario_Deve_LancarExcecao(DespesaRecorrente recorrente, Cartao cartaoOutroUsuario)
    {
        Action act = () => ConfirmacaoLigacaoRecorrenteService.ListarComprasCandidatas(
            recorrente, cartaoOutroUsuario.MontarCartoesUsuario(), adiadas: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartoesUsuario");
    }

    [Theory, DomainAutoData]
    public void ListarComprasCandidatas_Quando_DespesaDeOutroUsuarioNaLista_Deve_LancarExcecao(DespesaAdiada despesaOutroUsuario, Fixture fixture)
    {
        fixture.Freeze<IdUsuario>();
        DespesaRecorrente recorrente = fixture.Create<DespesaRecorrente>();
        Cartao cartao = fixture.Create<Cartao>();

        Action act = () => ConfirmacaoLigacaoRecorrenteService.ListarComprasCandidatas(
            recorrente, cartao.MontarCartoesUsuario(), [despesaOutroUsuario]);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("adiadas");
    }

    private static void DeveLigar(UnitResult<Erro> result, DespesaAdiada compra, DespesaRecorrente recorrente)
    {
        result.Should().Succeed();
        compra.IdDespesaRecorrente.Should().Be(recorrente.Id);
        compra.LigacaoRecorrente.Should().Be(LigacaoRecorrente.Vigente);
    }

    private static void DeveSerIncompativel(CenarioLigacaoRecorrente cenario, DespesaAdiada despesa) =>
        DeveFalharSemMudar<ErroCompraIncompativelComRecorrente>(cenario, despesa, cenario.CriarRecorrente(valor: 100m, margem: 20m));

    private static TErro DeveFalharSemMudar<TErro>(
        CenarioLigacaoRecorrente cenario,
        DespesaAdiada compra,
        DespesaRecorrente recorrente,
        params DespesaInteira[] despesasGravadas)
        where TErro : Erro
    {
        IdDespesaRecorrente? idRecorrente = compra.IdDespesaRecorrente;
        LigacaoRecorrente? ligacao = compra.LigacaoRecorrente;
        IdCategoriaDespesa? idCategoria = compra.IdCategoria;

        UnitResult<Erro> result = cenario.Confirmar(compra, recorrente, despesasGravadas);

        TErro erro = result.Should().Fail().Which.Should().BeOfType<TErro>().Subject;
        compra.IdDespesaRecorrente.Should().Be(idRecorrente);
        compra.LigacaoRecorrente.Should().Be(ligacao);
        compra.IdCategoria.Should().Be(idCategoria);
        return erro;
    }
}
