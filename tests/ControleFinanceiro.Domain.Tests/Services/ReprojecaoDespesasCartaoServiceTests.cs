using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Cartoes;
using ControleFinanceiro.Tests.Shared.Transacoes;
using CSharpFunctionalExtensions;
using CompraDeTeste = ControleFinanceiro.Domain.Tests.Services.ConciliacaoParcelasServiceTests.CompraDeTeste;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class ReprojecaoDespesasCartaoServiceTests
{
    [Theory, ReprojecaoAutoData]
    public void Reprojetar_Quando_ParcelaAguardaCobrancaEmMesSemFatura_Deve_VencerNoDiaNovoDoMesmoMes(
        Cartao cartao,
        CompraDeTeste compra,
        CicloFatura novoCiclo)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        ParcelaDespesa ultima = despesa.Parcelas[^1];
        MesReferencia mes = ultima.MesReferencia;
        cartao.MontarCartoesUsuario().AlterarCicloFatura(cartao, novoCiclo);

        Reprojetar(cartao, cartao.MontarCartoesUsuario(), importacoes: [], despesa);

        ultima.Pagamento.DataProjetada.Should().Be(VencimentoFatura.Projetado(mes, novoCiclo.DiaVencimento));
        ultima.MesReferencia.Should().Be(mes);
    }

    [Theory, ReprojecaoAutoData]
    public void Reprojetar_Quando_DiaNovoAlemDoFimDeFevereiro_Deve_VencerNoUltimoDiaDoMes(
        Cartao cartao,
        CompraDeTeste compra,
        DiaFechamentoCartao diaFechamento)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela(numero: 1, total: 3, data: _compraNovembro)).Single();
        cartao.MontarCartoesUsuario().AlterarCicloFatura(cartao, CicloFatura.Criar((DiaVencimentoCartao)31, diaFechamento));

        Reprojetar(cartao, cartao.MontarCartoesUsuario(), importacoes: [], despesa);

        despesa.Parcelas[2].Pagamento.DataProjetada.Should().Be(new DateOnly(2027, 02, 28));
    }

    [Theory, ReprojecaoAutoData]
    public void Reprojetar_Quando_ParcelasNaViradaDoAno_Deve_ManterOAnoDeCadaParcela(
        Cartao cartao,
        CompraDeTeste compra,
        CicloFatura novoCiclo)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela(numero: 1, total: 3, data: _compraNovembro)).Single();
        cartao.MontarCartoesUsuario().AlterarCicloFatura(cartao, novoCiclo);

        Reprojetar(cartao, cartao.MontarCartoesUsuario(), importacoes: [], despesa);

        despesa.Parcelas[0].Pagamento.DataProjetada.Should().Be(new DateOnly(2026, 12, novoCiclo.DiaVencimento));
        despesa.Parcelas[1].Pagamento.DataProjetada.Should().Be(new DateOnly(2027, 01, novoCiclo.DiaVencimento));
    }

    [Theory, ReprojecaoAutoData]
    public void Reprojetar_Quando_MesComFaturaImportadaPorOutroFinal_Deve_ManterAParcela(
        Cartao cartao,
        CompraDeTeste compra,
        CicloFatura novoCiclo,
        SufixoCartao outroSufixo,
        FaturasImportadasDeTeste faturas)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        ParcelaDespesa ultima = despesa.Parcelas[^1];
        Pagamento antes = ultima.Pagamento;
        cartao.MontarCartoesUsuario().AlterarCicloFatura(cartao, novoCiclo);
        Cartao outroFinal = cartao.OutroFinal(outroSufixo);
        faturas.Importar(outroFinal, (VencimentoFatura)antes.DataProjetada);

        Reprojetar(cartao, cartao.MontarCartoesUsuario(outroFinal), faturas.Importacoes, despesa);

        ultima.Pagamento.Should().Be(antes);
    }

    [Theory, ReprojecaoAutoData]
    public void Reprojetar_Quando_ParcelaCobrada_Deve_ManterAParcela(Cartao cartao, CompraDeTeste compra, CicloFatura novoCiclo)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        compra.Conciliar([despesa], [compra.Transacao(compra.Parcela(numero: 4))]);
        ParcelaDespesa cobrada = despesa.Parcelas[3];
        Pagamento antes = cobrada.Pagamento;
        cartao.MontarCartoesUsuario().AlterarCicloFatura(cartao, novoCiclo);

        Reprojetar(cartao, cartao.MontarCartoesUsuario(), importacoes: [], despesa);

        cobrada.Pagamento.Should().Be(antes);
    }

    [Theory, ReprojecaoAutoData]
    public void Reprojetar_Quando_ParcelaCancelada_Deve_ManterAParcela(
        Cartao cartao,
        CompraDeTeste compra,
        CenarioEstorno cenario,
        CicloFatura novoCiclo)
    {
        LancamentoCartao linhaTerceiraParcela = compra.Parcela();
        DespesaParcelada despesa = compra.Despesas(linhaTerceiraParcela).Single();
        cenario.CobrarEEstornar(despesa, linhaTerceiraParcela);
        ParcelaDespesa parcelaCancelada = despesa.Parcelas[^1];
        Pagamento antes = parcelaCancelada.Pagamento;
        cartao.MontarCartoesUsuario().AlterarCicloFatura(cartao, novoCiclo);

        Reprojetar(cartao, cartao.MontarCartoesUsuario(), importacoes: [], despesa);

        parcelaCancelada.FoiCancelada.Should().BeTrue();
        parcelaCancelada.Pagamento.Should().Be(antes);
    }

    [Theory, ReprojecaoAutoData]
    public void Reprojetar_Quando_ParcelaNasceuPaga_Deve_ManterAParcela(Cartao cartao, CompraDeTeste compra, CicloFatura novoCiclo)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        ParcelaDespesa paga = despesa.Parcelas[0];
        Pagamento antes = paga.Pagamento;
        cartao.MontarCartoesUsuario().AlterarCicloFatura(cartao, novoCiclo);

        Reprojetar(cartao, cartao.MontarCartoesUsuario(), importacoes: [], despesa);

        paga.Pagamento.Should().Be(antes);
    }

    [Theory, ReprojecaoAutoData]
    public void Reprojetar_Quando_ParceladaDeOutroCartao_Deve_ManterAsParcelas(Cartao cartao, CompraDeTeste compra, CicloFatura novoCiclo)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        Pagamento[] antes = despesa.Parcelas.Select(p => p.Pagamento).ToArray();
        Cartao cartaoOutroBanco = cartao.EmOutroBanco();
        cartaoOutroBanco.MontarCartoesUsuario().AlterarCicloFatura(cartaoOutroBanco, novoCiclo);

        Reprojetar(cartaoOutroBanco, cartao.MontarCartoesUsuario(cartaoOutroBanco), importacoes: [], despesa);

        despesa.Parcelas.Select(p => p.Pagamento).Should().Equal(antes);
    }

    [Theory, ReprojecaoAutoData]
    public void Reprojetar_Quando_AdiadaDaRecorrenteEmMesSemFatura_Deve_FicarComoAProjecaoDoMesNoCicloNovo(
        Cartao cartao,
        DespesaRecorrente recorrente,
        MesReferencia mes,
        CicloFatura novoCiclo)
    {
        DespesaAdiada adiada = ProjetarAdiada(recorrente, cartao, mes);
        cartao.MontarCartoesUsuario().AlterarCicloFatura(cartao, novoCiclo);

        ReprojetarAdiada(cartao, importacoes: [], recorrente, adiada);

        DespesaAdiada esperada = ProjetarAdiada(recorrente, cartao, mes);
        adiada.Pagamento.Should().Be(esperada.Pagamento);
        adiada.DataOcorrencia.Should().Be(esperada.DataOcorrencia);
        adiada.MesReferencia.Should().Be(mes);
    }

    [Theory, ReprojecaoAutoData]
    public void Reprojetar_Quando_AdiadaAvulsa_Deve_ManterADespesa(Cartao cartao, DespesaAdiada avulsa, CicloFatura novoCiclo)
    {
        Pagamento antes = avulsa.Pagamento;
        DateOnly dataOcorrenciaAntes = avulsa.DataOcorrencia;
        cartao.MontarCartoesUsuario().AlterarCicloFatura(cartao, novoCiclo);

        ReprojetarAdiada(cartao, importacoes: [], recorrente: null, avulsa);

        avulsa.Pagamento.Should().Be(antes);
        avulsa.DataOcorrencia.Should().Be(dataOcorrenciaAntes);
    }

    [Theory, ReprojecaoAutoData]
    public void Reprojetar_Quando_AdiadaDeOutroCartao_Deve_ManterADespesa(
        Cartao cartao,
        DespesaRecorrente recorrente,
        MesReferencia mes,
        CicloFatura novoCiclo)
    {
        DespesaAdiada adiada = ProjetarAdiada(recorrente, cartao, mes);
        Pagamento antes = adiada.Pagamento;
        DateOnly dataOcorrenciaAntes = adiada.DataOcorrencia;
        Cartao cartaoOutroBanco = cartao.EmOutroBanco();
        cartaoOutroBanco.MontarCartoesUsuario().AlterarCicloFatura(cartaoOutroBanco, novoCiclo);

        ReprojecaoDespesasCartaoService.Reprojetar(
            cartao.IdUsuario,
            cartaoOutroBanco.Id,
            cartao.MontarCartoesUsuario(cartaoOutroBanco),
            importacoesFaturas: [],
            parceladas: [],
            [adiada],
            [recorrente]);

        adiada.Pagamento.Should().Be(antes);
        adiada.DataOcorrencia.Should().Be(dataOcorrenciaAntes);
    }

    [Theory, ReprojecaoAutoData]
    public void Reprojetar_Quando_AdiadaCobradaPelaFatura_Deve_ManterADespesa(
        Cartao cartao,
        DespesaRecorrente recorrente,
        MesReferencia mes,
        CicloFatura novoCiclo,
        TransacoesDeTeste transacoes,
        LancamentoConta linhaCompra)
    {
        DespesaAdiada adiada = ProjetarAdiada(recorrente, cartao, mes);
        TransacoesDeTeste transacoesFaturaDespesa = transacoes.CopiarParaFatura((VencimentoFatura)adiada.Pagamento.DataProjetada);
        Transacao compra = transacoesFaturaDespesa.DoCartao(cartao, linhaCompra.NoCartaoComValor(-recorrente.Valor));
        UnitResult<Erro> vinculo = VinculoTransacaoService.Vincular(compra, adiada, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(adiada.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(adiada.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(adiada.IdUsuario, empresas: []), cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false);
        Pagamento antes = adiada.Pagamento;
        DateOnly dataOcorrenciaAntes = adiada.DataOcorrencia;
        cartao.MontarCartoesUsuario().AlterarCicloFatura(cartao, novoCiclo);

        ReprojetarAdiada(cartao, importacoes: [], recorrente, adiada);

        vinculo.Should().Succeed();
        adiada.Pagamento.Should().Be(antes);
        adiada.DataOcorrencia.Should().Be(dataOcorrenciaAntes);
    }

    [Theory, ReprojecaoAutoData]
    public void Reprojetar_Quando_AdiadaEmMesComFaturaImportada_Deve_ManterADespesa(
        Cartao cartao,
        DespesaRecorrente recorrente,
        MesReferencia mes,
        CicloFatura novoCiclo,
        FaturasImportadasDeTeste faturas)
    {
        DespesaAdiada adiada = ProjetarAdiada(recorrente, cartao, mes);
        Pagamento antes = adiada.Pagamento;
        DateOnly dataOcorrenciaAntes = adiada.DataOcorrencia;
        faturas.Importar(cartao, (VencimentoFatura)antes.DataProjetada);
        cartao.MontarCartoesUsuario().AlterarCicloFatura(cartao, novoCiclo);

        ReprojetarAdiada(cartao, faturas.Importacoes, recorrente, adiada);

        adiada.Pagamento.Should().Be(antes);
        adiada.DataOcorrencia.Should().Be(dataOcorrenciaAntes);
    }

    [Theory, ReprojecaoAutoData]
    public void Reprojetar_Quando_ParceladasEAdiadaComCicloNovo_Deve_RetornarAsDespesasReprojetadas(
        Cartao cartao,
        CompraDeTeste compra,
        DespesaRecorrente recorrente,
        MesReferencia mes,
        CicloFatura novoCiclo)
    {
        IReadOnlyList<DespesaParcelada> parceladas = compra.Despesas(compra.Parcela(), compra.Parcela());
        DespesaAdiada adiada = ProjetarAdiada(recorrente, cartao, mes);
        cartao.MontarCartoesUsuario().AlterarCicloFatura(cartao, novoCiclo);

        ReprojecaoDespesasCartao result = ReprojecaoDespesasCartaoService.Reprojetar(
            cartao.IdUsuario,
            cartao.Id,
            cartao.MontarCartoesUsuario(),
            importacoesFaturas: [],
            parceladas,
            [adiada],
            [recorrente]);

        result.Parceladas.Should().Equal(parceladas);
        result.Adiadas.Should().Equal(adiada);
    }

    [Theory, ReprojecaoAutoData]
    public void Reprojetar_Quando_ChamadoDeNovo_Deve_RetornarNenhuma(Cartao cartao, CompraDeTeste compra, CicloFatura novoCiclo)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        cartao.MontarCartoesUsuario().AlterarCicloFatura(cartao, novoCiclo);
        Reprojetar(cartao, cartao.MontarCartoesUsuario(), importacoes: [], despesa);

        ReprojecaoDespesasCartao result = Reprojetar(cartao, cartao.MontarCartoesUsuario(), importacoes: [], despesa);

        result.Parceladas.Should().BeEmpty();
        result.Adiadas.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Reprojetar_Quando_ParceladaDeOutroUsuario_Deve_LancarExcecao(Cartao cartao, DespesaParcelada parceladaOutroUsuario)
    {
        Action act = () => Reprojetar(cartao, cartao.MontarCartoesUsuario(), importacoes: [], parceladaOutroUsuario);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("parceladas");
    }

    [Theory, DomainAutoData]
    public void Reprojetar_Quando_CartaoForaDaColecao_Deve_LancarExcecao(Cartao cartao, SufixoCartao outroSufixo)
    {
        Cartao cartaoForaColecao = cartao.OutroFinal(outroSufixo);

        Action act = () => Reprojetar(cartaoForaColecao, cartao.MontarCartoesUsuario(), importacoes: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("id");
    }

    [Theory, ReprojecaoAutoData]
    public void Reprojetar_Quando_RecorrenteDaAdiadaAusente_Deve_LancarExcecao(Cartao cartao, DespesaRecorrente recorrente, MesReferencia mes)
    {
        DespesaAdiada adiada = ProjetarAdiada(recorrente, cartao, mes);

        Action act = () => ReprojetarAdiada(cartao, importacoes: [], recorrente: null, adiada);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("recorrentes");
    }

    /// <summary>A compra de novembro de 2026: as parcelas vencem de dezembro a fevereiro de 2027, na virada do ano.</summary>
    private static readonly DateOnly _compraNovembro = new(2026, 11, 10);

    private static ReprojecaoDespesasCartao Reprojetar(
        Cartao cartao,
        CartoesUsuario cartoesUsuario,
        IReadOnlyCollection<ImportacaoFatura> importacoes,
        params DespesaParcelada[] parceladas)
    {
        return ReprojecaoDespesasCartaoService.Reprojetar(
            cartao.IdUsuario,
            cartao.Id,
            cartoesUsuario,
            importacoes,
            parceladas,
            adiadas: [],
            recorrentes: []);
    }

    /// <param name="recorrente">A recorrente de que a adiada nasceu, ou nulo para a lista de recorrentes vazia.</param>
    private static ReprojecaoDespesasCartao ReprojetarAdiada(
        Cartao cartao,
        IReadOnlyCollection<ImportacaoFatura> importacoes,
        DespesaRecorrente? recorrente,
        DespesaAdiada adiada)
    {
        return ReprojecaoDespesasCartaoService.Reprojetar(
            cartao.IdUsuario,
            cartao.Id,
            cartao.MontarCartoesUsuario(),
            importacoes,
            parceladas: [],
            [adiada],
            recorrente is null ? [] : [recorrente]);
    }

    private static DespesaAdiada ProjetarAdiada(DespesaRecorrente recorrente, Cartao cartao, MesReferencia mes) =>
        ProjecaoDespesasRecorrentesService.ProjetarComPagamentoAdiado(recorrente, cartao, mes);

    /// <summary>
    /// O usuário e o cartão congelados, e a recorrente no crédito: a compra, as despesas, as faturas importadas e a
    /// recorrente saem desse cartão.
    /// </summary>
    private sealed class ReprojecaoAutoDataAttribute : UsuarioUnicoAutoDataAttribute
    {
        public ReprojecaoAutoDataAttribute()
            : base(fixture =>
            {
                fixture.Freeze<Cartao>();
                fixture.Inject(FormaPagamento.Credito);
            })
        {
        }
    }
}
