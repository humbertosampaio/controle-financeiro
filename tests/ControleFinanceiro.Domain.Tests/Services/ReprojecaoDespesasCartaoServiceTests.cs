using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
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
        cartao.AlterarCicloFatura(novoCiclo);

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
        cartao.AlterarCicloFatura(CicloFatura.Criar((DiaVencimentoCartao)31, diaFechamento));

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
        cartao.AlterarCicloFatura(novoCiclo);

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
        cartao.AlterarCicloFatura(novoCiclo);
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
        cartao.AlterarCicloFatura(novoCiclo);

        Reprojetar(cartao, cartao.MontarCartoesUsuario(), importacoes: [], despesa);

        cobrada.Pagamento.Should().Be(antes);
    }

    [Theory, ReprojecaoAutoData]
    public void Reprojetar_Quando_ParcelaNasceuPaga_Deve_ManterAParcela(Cartao cartao, CompraDeTeste compra, CicloFatura novoCiclo)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        ParcelaDespesa paga = despesa.Parcelas[0];
        Pagamento antes = paga.Pagamento;
        cartao.AlterarCicloFatura(novoCiclo);

        Reprojetar(cartao, cartao.MontarCartoesUsuario(), importacoes: [], despesa);

        paga.Pagamento.Should().Be(antes);
    }

    [Theory, ReprojecaoAutoData]
    public void Reprojetar_Quando_ParceladaDeOutroCartao_Deve_ManterAsParcelas(Cartao cartao, CompraDeTeste compra, CicloFatura novoCiclo)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        Pagamento[] antes = despesa.Parcelas.Select(p => p.Pagamento).ToArray();
        Cartao cartaoOutroBanco = cartao.EmOutroBanco();
        cartaoOutroBanco.AlterarCicloFatura(novoCiclo);

        Reprojetar(cartaoOutroBanco, cartao.MontarCartoesUsuario(cartaoOutroBanco), importacoes: [], despesa);

        despesa.Parcelas.Select(p => p.Pagamento).Should().Equal(antes);
    }

    [Theory, ReprojecaoAutoData]
    public void Reprojetar_Quando_ParceladasComCicloNovo_Deve_ContarAsDespesasReprojetadas(
        Cartao cartao,
        CompraDeTeste compra,
        CicloFatura novoCiclo)
    {
        IReadOnlyList<DespesaParcelada> despesas = compra.Despesas(compra.Parcela(), compra.Parcela());
        cartao.AlterarCicloFatura(novoCiclo);

        ReprojecaoDespesasCartao result = Reprojetar(cartao, cartao.MontarCartoesUsuario(), importacoes: [], despesas.ToArray());

        result.Should().Be(new ReprojecaoDespesasCartao(Parceladas: 2, Adiadas: 0));
    }

    [Theory, ReprojecaoAutoData]
    public void Reprojetar_Quando_ChamadoDeNovo_Deve_RetornarNenhuma(Cartao cartao, CompraDeTeste compra, CicloFatura novoCiclo)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        cartao.AlterarCicloFatura(novoCiclo);
        Reprojetar(cartao, cartao.MontarCartoesUsuario(), importacoes: [], despesa);

        ReprojecaoDespesasCartao result = Reprojetar(cartao, cartao.MontarCartoesUsuario(), importacoes: [], despesa);

        result.Should().Be(ReprojecaoDespesasCartao.Nenhuma);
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

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartoesUsuario");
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

    /// <summary>O usuário e o cartão congelados: a compra, as despesas e as faturas importadas saem desse cartão.</summary>
    private sealed class ReprojecaoAutoDataAttribute : UsuarioUnicoAutoDataAttribute
    {
        public ReprojecaoAutoDataAttribute()
            : base(fixture => fixture.Freeze<Cartao>())
        {
        }
    }
}
