using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations;
using ControleFinanceiro.Tests.Shared.Respostas;
using CSharpFunctionalExtensions;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

public sealed class CartaoSincronizadoParaModeloTests
{
    [Theory, CartaoSincronizadoAutoData]
    public void Serializar_Quando_FaturasNaoFecham_Deve_AcrescentarApenasOsAvisosNaOrdem(CartaoOpenFinance cartao, FaturasCartaoDto faturas)
    {
        JsonObject json = CartaoSincronizadoParaModelo.De(new CartaoSincronizadoDto(cartao, faturas)).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("final", "periodo", "jaImportadas", "faturas", "avisos");
        json["avisos"]!
            .AsArray()
            .Select(aviso => aviso!.GetValue<string>())
            .Should()
            .Equal(faturas.DiferencasTotal.Select(diferenca => diferenca.Aviso));
    }

    [Theory, CartaoSincronizadoAutoData]
    public void Serializar_Quando_FaturasFecham_Deve_TerSomenteOsCamposPermitidosSemAvisos(CartaoOpenFinance cartao, FaturasCartaoDto modelo)
    {
        FaturasCartaoDto faturas = modelo with { DiferencasTotal = [] };

        JsonObject json = CartaoSincronizadoParaModelo.De(new CartaoSincronizadoDto(cartao, faturas)).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("final", "periodo", "jaImportadas", "faturas");
        json.Texto("final").Should().Be(cartao.SufixoPrincipal);
        json["faturas"]!.AsArray().Should().HaveSameCount(faturas.Novas);
    }

    [Theory, CartaoSincronizadoAutoData]
    public void Serializar_Quando_Recusado_Deve_TerApenasOFinalEOCodigoDaRecusa(CartaoOpenFinance cartao, RecusaOrigemDto recusa)
    {
        JsonObject json = CartaoSincronizadoParaModelo.De(new CartaoSincronizadoDto(cartao, recusa)).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("final", "recusa");
        json.Texto("recusa").Should().Be(recusa.Codigo);
        json.ToJsonString().Should().NotContain(recusa.Mensagem);
    }

    [Theory, CartaoSincronizadoAutoData]
    public void Serializar_Quando_FonteNaoInformaOPrincipal_Deve_OmitirOFinal(
        Banco banco,
        ReferenciaOpenFinance referencia,
        RecusaOrigemDto recusa)
    {
        CartaoOpenFinance cartaoSemPrincipal = CartaoOpenFinance.Criar(banco, referencia, sufixoPrincipal: null, sufixosAdicionais: []);

        JsonObject json = CartaoSincronizadoParaModelo.De(new CartaoSincronizadoDto(cartaoSemPrincipal, recusa)).Serializar();

        json.Select(campo => campo.Key).Should().Equal("recusa");
    }

    [Theory, CartaoSincronizadoAutoData]
    public void Serializar_Quando_FaturaGravada_Deve_TerSomenteOsCamposPermitidos(FaturaSincronizadaDto fatura)
    {
        JsonObject json = FaturaSincronizadaParaModelo.De(fatura).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("vencimento", "cartoes", "beneficiariosSemAlias");
        DateOnly.ParseExact(json.Texto("vencimento"), "yyyy-MM-dd").Should().Be(fatura.Vencimento);
    }

    [Theory, CartaoSincronizadoAutoData]
    public void Serializar_Quando_FaturaGravada_Deve_TerEmCadaCartaoApenasOFinalEAsContagens(FaturaSincronizadaDto fatura)
    {
        JsonObject json = FaturaSincronizadaParaModelo.De(fatura).Serializar();

        JsonObject[] cartoes = json["cartoes"]!.AsArray().Select(cartao => cartao!.AsObject()).ToArray();
        cartoes.Should().HaveSameCount(fatura.Importacao.Value.Cartoes);
        cartoes.Should().AllSatisfy(cartao => cartao.Select(campo => campo.Key).Should().BeEquivalentTo(
            "final", "lidas", "novas", "jaExistentes", "despesasParceladas", "despesasAdiadas"));
        cartoes.Select(cartao => cartao.Texto("final")).Should().Equal(fatura.Importacao.Value.Cartoes.Select(cartao => (string)cartao.Sufixo));
    }

    [Theory, CartaoSincronizadoAutoData]
    public void Serializar_Quando_ConferenciasDaFaturaFalham_Deve_LevarOsAvisosNaOrdem(
        VencimentoFatura vencimento,
        FaturaImportadaDto importada,
        string avisoPagamentoAnterior,
        string avisoCicloCartoes)
    {
        FaturaImportadaDto comAvisos = importada with
        {
            PagamentoFaturaAnterior = Result.Failure(avisoPagamentoAnterior),
            VencimentoCicloCartoes = Result.Failure(avisoCicloCartoes),
        };

        JsonObject json = FaturaSincronizadaParaModelo.De(new FaturaSincronizadaDto(vencimento, comAvisos)).Serializar();

        json["avisos"]!.AsArray().Select(aviso => aviso!.GetValue<string>()).Should().Equal(avisoPagamentoAnterior, avisoCicloCartoes);
    }

    [Theory, CartaoSincronizadoAutoData]
    public void Serializar_Quando_FaturaRecusada_Deve_TerApenasOVencimentoEOCodigoDaRecusa(VencimentoFatura vencimento, RecusaOrigemDto recusa)
    {
        JsonObject json = FaturaSincronizadaParaModelo.De(new FaturaSincronizadaDto(vencimento, recusa)).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("vencimento", "recusa");
        json.Texto("recusa").Should().Be(recusa.Codigo);
        json.ToJsonString().Should().NotContain(recusa.Mensagem);
    }

    /// <summary>
    /// As conferências da fatura passam, e a fatura sincronizada pedida pelo teste, sozinha ou nas novas do cartão, é a
    /// gravada: o caso que muda uma delas parte dela com <c>with</c> ou monta a recusa.
    /// </summary>
    private sealed class CartaoSincronizadoAutoDataAttribute : DomainAutoDataAttribute
    {
        public CartaoSincronizadoAutoDataAttribute()
            : base(fixture =>
            {
                fixture.Customize(new TextoSemDocumentoCustomization());
                fixture.Customize(new RecusaOrigemDtoCustomization());
                fixture.Register(Result.Success);
                fixture.Register((VencimentoFatura vencimento, FaturaImportadaDto importada) => new FaturaSincronizadaDto(vencimento, importada));
            })
        {
        }
    }
}
