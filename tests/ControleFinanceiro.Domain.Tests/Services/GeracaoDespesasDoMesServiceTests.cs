using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class GeracaoDespesasDoMesServiceTests
{
    [Theory, DomainAutoData]
    public void GerarParaMes_Quando_DespesasRecorrentesSemCartao_Deve_RetornarUmaDespesaSimplesPorRecorrente(
        [Frozen] IdUsuario idUsuario,
        MesReferencia mesReferencia,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Pix);
        List<DespesaRecorrente> recorrentes = fixture.CreateMany<DespesaRecorrente>().ToList();

        Result<GeracaoDespesasDoMes> result = GeracaoDespesasDoMesService.GerarParaMes(
            idUsuario, recorrentes, cartoesDoUsuario: new CartoesUsuario(idUsuario, cartoes: []), despesasDoMes: [], importacoesFaturaMes: [], mesReferencia);

        IReadOnlyList<Despesa> despesas = result.Should().Succeed().Which.Geradas;
        despesas.Should().HaveSameCount(recorrentes);
        despesas.Should().AllSatisfy(despesa =>
        {
            despesa.IdUsuario.Should().Be(idUsuario);
            despesa.Should().BeOfType<DespesaSimples>().Which.MesReferencia.Should().Be(mesReferencia);
        });
    }

    [Theory, DomainAutoData]
    public void GerarParaMes_Quando_DespesasRecorrentesNoCredito_Deve_RetornarUmaDespesaAdiadaPorRecorrente(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Cartao cartao,
        SufixoCartao outroSufixo,
        MesReferencia mesReferencia,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Credito);
        List<DespesaRecorrente> recorrentes = fixture.CreateMany<DespesaRecorrente>().ToList();

        Result<GeracaoDespesasDoMes> result = GeracaoDespesasDoMesService.GerarParaMes(
            idUsuario, recorrentes, cartao.OutroFinal(outroSufixo).MontarCartoesUsuario(cartao), despesasDoMes: [], importacoesFaturaMes: [], mesReferencia);

        IReadOnlyList<Despesa> despesas = result.Should().Succeed().Which.Geradas;
        despesas.Should().HaveSameCount(recorrentes);
        despesas.Should().AllSatisfy(despesa =>
        {
            despesa.IdUsuario.Should().Be(idUsuario);
            despesa.Should().BeOfType<DespesaAdiada>().Which.MesReferencia.Should().Be(mesReferencia);
        });
    }

    [Theory, DomainAutoData]
    public void GerarParaMes_Quando_ParceladaNaLista_Deve_GerarTodasAsRecorrentes(
        [Frozen] IdUsuario idUsuario,
        DespesaParcelada parcelada,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Pix);
        List<DespesaRecorrente> recorrentes = fixture.CreateMany<DespesaRecorrente>().ToList();

        Result<GeracaoDespesasDoMes> result = GeracaoDespesasDoMesService.GerarParaMes(
            idUsuario, recorrentes, cartoesDoUsuario: new CartoesUsuario(idUsuario, cartoes: []), [parcelada], importacoesFaturaMes: [], parcelada.Parcelas[0].MesReferencia);

        result.Should().Succeed().Which.Geradas.Should().HaveSameCount(recorrentes).And.OnlyContain(d => d.IdUsuario == idUsuario);
    }

    [Theory, DomainAutoData]
    public void GerarParaMes_Quando_CartaoDaRecorrenteForaDaLista_Deve_LancarExcecao(
        [Frozen] IdUsuario idUsuario,
        Cartao outroCartao,
        MesReferencia mesReferencia,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Credito);
        DespesaRecorrente recorrente = fixture.Create<DespesaRecorrente>();

        Action act = () => GeracaoDespesasDoMesService.GerarParaMes(
            idUsuario, [recorrente], outroCartao.MontarCartoesUsuario(), despesasDoMes: [], importacoesFaturaMes: [], mesReferencia);

        act.Should()
            .ThrowExactly<ArgumentException>()
            .WithMessage("O cartão não está na lista.*")
            .WithParameterName("cartoesUsuario");
    }

    [Theory, DomainAutoData]
    public void GerarParaMes_Quando_MesDeInicio_Deve_GerarADespesa(
        [Frozen] IdUsuario idUsuario,
        [Frozen] MesInicioRecorrente mesInicio,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Pix);
        DespesaRecorrente recorrente = fixture.Create<DespesaRecorrente>();

        Result<GeracaoDespesasDoMes> result = GeracaoDespesasDoMesService.GerarParaMes(
            idUsuario, [recorrente], cartoesDoUsuario: new CartoesUsuario(idUsuario, cartoes: []), despesasDoMes: [], importacoesFaturaMes: [], mesInicio);

        result.Should().Succeed()
            .Which.Geradas.Should().ContainSingle()
            .Which.IdDespesaRecorrente.Should().Be(recorrente.Id);
    }

    [Theory, DomainAutoData]
    public void GerarParaMes_Quando_RecorrenteNaoVigente_Deve_DeixarDeForaDeTodosOsGrupos(
        [Frozen] IdUsuario idUsuario,
        [Frozen] MesInicioRecorrente mesInicio,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Pix);
        DespesaRecorrente recorrenteNaoVigente = fixture.Create<DespesaRecorrente>();

        Result<GeracaoDespesasDoMes> result = GeracaoDespesasDoMesService.GerarParaMes(
            idUsuario, [recorrenteNaoVigente], cartoesDoUsuario: new CartoesUsuario(idUsuario, cartoes: []), despesasDoMes: [], importacoesFaturaMes: [], mesInicio.Value.Anterior());

        GeracaoDespesasDoMes geracao = result.Should().Succeed().Subject;
        geracao.Geradas.Should().BeEmpty();
        geracao.Ligadas.Should().BeEmpty();
        geracao.AConfirmar.Should().BeEmpty();
        geracao.SemCompra.Should().BeEmpty();
        geracao.JaComDespesa.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void GerarParaMes_Quando_SemDespesasRecorrentes_Deve_RetornarListaVazia(
        IdUsuario idUsuario,
        MesReferencia mesReferencia)
    {
        Result<GeracaoDespesasDoMes> result = GeracaoDespesasDoMesService.GerarParaMes(
            idUsuario, recorrentes: [], cartoesDoUsuario: new CartoesUsuario(idUsuario, cartoes: []), despesasDoMes: [], importacoesFaturaMes: [], mesReferencia);

        result.Should().Succeed()
            .Which.Geradas.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void GerarParaMes_Quando_RecorrenteJaTemDespesaNoMes_Deve_GerarSoAsQueFaltam(
        [Frozen] IdUsuario idUsuario,
        MesReferencia mesReferencia,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Pix);
        DespesaRecorrente comDespesa = fixture.Create<DespesaRecorrente>();
        DespesaRecorrente semDespesa = fixture.Create<DespesaRecorrente>();
        Despesa despesaExistente = GeracaoDespesasDoMesService.GerarComPagamentoImediato(comDespesa, mesReferencia).Value;

        Result<GeracaoDespesasDoMes> result = GeracaoDespesasDoMesService.GerarParaMes(
            idUsuario, [comDespesa, semDespesa], cartoesDoUsuario: new CartoesUsuario(idUsuario, cartoes: []), [despesaExistente], importacoesFaturaMes: [], mesReferencia);

        Despesa gerada = result.Should().Succeed()
            .Which.Geradas.Should().ContainSingle().Subject;
        gerada.IdDespesaRecorrente.Should().Be(semDespesa.Id);
        gerada.IdUsuario.Should().Be(idUsuario);
    }

    [Theory, DomainAutoData]
    public void GerarParaMes_Quando_DespesaDoMesSemRecorrente_Deve_GerarTodasAsRecorrentes(
        [Frozen] IdUsuario idUsuario,
        TextoObrigatorio descricao,
        IdBeneficiario idBeneficiario,
        ReaisPositivo valor,
        MesReferencia mesReferencia,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Pix);
        List<DespesaRecorrente> recorrentes = fixture.CreateMany<DespesaRecorrente>().ToList();
        DespesaSimples despesaAvulsa = DespesaSimples
            .Criar(idUsuario, idBeneficiario, descricao, idCategoria: null, mesReferencia.Inicio, FormaPagamento.Pix, valor)
            .Value;

        Result<GeracaoDespesasDoMes> result = GeracaoDespesasDoMesService.GerarParaMes(
            idUsuario, recorrentes, cartoesDoUsuario: new CartoesUsuario(idUsuario, cartoes: []), [despesaAvulsa], importacoesFaturaMes: [], mesReferencia);

        result.Should().Succeed()
            .Which.Geradas.Should().HaveSameCount(recorrentes);
    }

    [Theory, DomainAutoData]
    public void GerarParaMes_Quando_JaneiroGeradoDeNovoNoCredito_Deve_RetornarListaVazia(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Cartao cartao,
        Fixture fixture)
    {
        MesReferencia janeiro = MesReferencia.Criar(mes: 01, ano: 2027).Value;
        fixture.Inject(FormaPagamento.Credito);
        List<DespesaRecorrente> recorrentes = fixture.CreateMany<DespesaRecorrente>().ToList();
        IReadOnlyList<Despesa> geradas = GeracaoDespesasDoMesService.GerarParaMes(
            idUsuario, recorrentes, cartao.MontarCartoesUsuario(), despesasDoMes: [], importacoesFaturaMes: [], janeiro).Value.Geradas;

        Result<GeracaoDespesasDoMes> result = GeracaoDespesasDoMesService.GerarParaMes(
            idUsuario, recorrentes, cartao.MontarCartoesUsuario(), geradas.ToArray(), importacoesFaturaMes: [], janeiro);

        result.Should().Succeed()
            .Which.Geradas.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void GerarParaMes_Quando_DespesaDoMesDeOutroUsuario_Deve_LancarExcecao(
        IdUsuario outroUsuario,
        MesReferencia mesReferencia,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Pix);
        DespesaRecorrente recorrente = fixture.Create<DespesaRecorrente>();
        fixture.Inject(outroUsuario);
        DespesaRecorrente recorrenteDeOutroUsuario = fixture.Create<DespesaRecorrente>();
        Despesa despesaDeOutroUsuario = GeracaoDespesasDoMesService
            .GerarComPagamentoImediato(recorrenteDeOutroUsuario, mesReferencia)
            .Value;

        Action act = () => GeracaoDespesasDoMesService.GerarParaMes(
            recorrente.IdUsuario, [recorrente], cartoesDoUsuario: new CartoesUsuario(recorrente.IdUsuario, cartoes: []), [despesaDeOutroUsuario], importacoesFaturaMes: [], mesReferencia);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("despesasDoMes");
    }

    [Theory, DomainAutoData]
    public void GerarParaMes_Quando_DespesaDeOutroMes_Deve_LancarExcecao(
        MesReferencia mesReferencia,
        MesReferencia outroMes,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Pix);
        DespesaRecorrente recorrente = fixture.Create<DespesaRecorrente>();
        Despesa despesaDeOutroMes = GeracaoDespesasDoMesService.GerarComPagamentoImediato(recorrente, outroMes).Value;

        Action act = () => GeracaoDespesasDoMesService.GerarParaMes(
            recorrente.IdUsuario, [recorrente], cartoesDoUsuario: new CartoesUsuario(recorrente.IdUsuario, cartoes: []), [despesaDeOutroMes], importacoesFaturaMes: [], mesReferencia);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("despesasDoMes");
    }

    [Theory, DomainAutoData]
    public void GerarParaMes_Quando_RecorrenteDeOutroUsuario_Deve_LancarExcecao(
        IdUsuario idUsuario,
        DespesaRecorrente recorrenteOutroUsuario,
        MesReferencia mesReferencia)
    {
        Action act = () => GeracaoDespesasDoMesService.GerarParaMes(
            idUsuario, [recorrenteOutroUsuario], cartoesDoUsuario: new CartoesUsuario(idUsuario, cartoes: []), despesasDoMes: [], importacoesFaturaMes: [], mesReferencia);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("recorrentes");
    }

    [Theory, DomainAutoData]
    public void GerarParaMes_Quando_CartaoDeOutroUsuario_Deve_LancarExcecao(
        IdUsuario idUsuario,
        Cartao cartaoOutroUsuario,
        MesReferencia mesReferencia)
    {
        Action act = () => GeracaoDespesasDoMesService.GerarParaMes(
            idUsuario, recorrentes: [], cartaoOutroUsuario.MontarCartoesUsuario(), despesasDoMes: [], importacoesFaturaMes: [], mesReferencia);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartoesDoUsuario");
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_FaturaImportadaPorOutroFinal_Deve_NaoGerarNada(
        Cartao cartao,
        SufixoCartao outroSufixo,
        DespesaRecorrente recorrente,
        FaturasImportadasDeTeste faturas,
        VencimentoFatura vencimento)
    {
        Cartao cartaoOutroFinal = cartao.OutroFinal(outroSufixo);
        faturas.Importar(cartaoOutroFinal, vencimento);

        Result<GeracaoDespesasDoMes> result = GeracaoDespesasDoMesService.GerarParaMes(
            cartao.IdUsuario, [recorrente], cartao.MontarCartoesUsuario(cartaoOutroFinal), despesasDoMes: [], faturas.Importacoes, vencimento.Mes);

        GeracaoDespesasDoMes geracao = result.Should().Succeed().Which;
        geracao.Geradas.Should().BeEmpty();
        geracao.SemCompra.Should().Equal(recorrente);
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_FaturaImportadaVenceNoutroDiaDoMes_Deve_NaoGerarNada(
        Cartao cartao,
        DespesaRecorrente recorrente,
        FaturasImportadasDeTeste faturas,
        MesReferencia mes)
    {
        DateOnly vencimentoProjetado = cartao.ObterVencimentoNoMes(mes);
        DateOnly outroDia = vencimentoProjetado.Day == 1 ? vencimentoProjetado.AddDays(1) : vencimentoProjetado.AddDays(-1);
        faturas.Importar(cartao, VencimentoFatura.Criar(outroDia));

        Result<GeracaoDespesasDoMes> result = GeracaoDespesasDoMesService.GerarParaMes(
            cartao.IdUsuario, [recorrente], cartao.MontarCartoesUsuario(), despesasDoMes: [], faturas.Importacoes, mes);

        GeracaoDespesasDoMes geracao = result.Should().Succeed().Which;
        geracao.Geradas.Should().BeEmpty();
        geracao.SemCompra.Should().Equal(recorrente);
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_FaturaImportadaDeOutroMes_Deve_GerarADespesa(
        Cartao cartao,
        DespesaRecorrente recorrente,
        FaturasImportadasDeTeste faturas,
        VencimentoFatura vencimento)
    {
        faturas.Importar(cartao, vencimento);

        Result<GeracaoDespesasDoMes> result = GeracaoDespesasDoMesService.GerarParaMes(
            cartao.IdUsuario, [recorrente], cartao.MontarCartoesUsuario(), despesasDoMes: [], faturas.Importacoes, vencimento.Mes.Posterior());

        DeveTerGeradoApenasADespesaDe(recorrente, result);
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_FaturaImportadaDeOutroCartao_Deve_GerarADespesa(
        Cartao cartao,
        DespesaRecorrente recorrente,
        FaturasImportadasDeTeste faturas,
        VencimentoFatura vencimento)
    {
        Cartao cartaoOutroBanco = cartao.EmOutroBanco();
        faturas.Importar(cartaoOutroBanco, vencimento);

        Result<GeracaoDespesasDoMes> result = GeracaoDespesasDoMesService.GerarParaMes(
            cartao.IdUsuario, [recorrente], cartao.MontarCartoesUsuario(cartaoOutroBanco), despesasDoMes: [], faturas.Importacoes, vencimento.Mes);

        DeveTerGeradoApenasADespesaDe(recorrente, result);
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_RecorrenteNoPixEFaturaImportada_Deve_GerarADespesa(
        Cartao cartao,
        FaturasImportadasDeTeste faturas,
        VencimentoFatura vencimento,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Pix);
        DespesaRecorrente recorrente = fixture.Create<DespesaRecorrente>();
        faturas.Importar(cartao, vencimento);

        Result<GeracaoDespesasDoMes> result = GeracaoDespesasDoMesService.GerarParaMes(
            cartao.IdUsuario, [recorrente], cartao.MontarCartoesUsuario(), despesasDoMes: [], faturas.Importacoes, vencimento.Mes);

        DeveTerGeradoApenasADespesaDe(recorrente, result);
    }

    [Theory, DomainAutoData]
    public void GerarParaMes_Quando_ImportacaoDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, ImportacaoFatura importacaoOutroUsuario)
    {
        Action act = () => GeracaoDespesasDoMesService.GerarParaMes(
            idUsuario,
            recorrentes: [],
            cartoesDoUsuario: new CartoesUsuario(idUsuario, cartoes: []),
            despesasDoMes: [],
            [importacaoOutroUsuario],
            importacaoOutroUsuario.MesVencimento);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("importacoesFaturaMes");
    }

    [Theory, DomainAutoData]
    public void GerarComPagamentoAdiado_Quando_FormaPagamentoCredito_Deve_RetornarDespesaAdiadaDoUsuarioDaRecorrente(
        [Frozen] Cartao cartao,
        MesReferencia mesReferencia,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Credito);
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        Result<Despesa> result = GeracaoDespesasDoMesService.GerarComPagamentoAdiado(despesaRecorrente, cartao, mesReferencia);

        DespesaAdiada despesa = result.Should().Succeed()
            .Which.Should().BeOfType<DespesaAdiada>().Subject;
        despesa.IdUsuario.Should().Be(despesaRecorrente.IdUsuario);
    }

    [Theory, DomainAutoData]
    public void GerarComPagamentoAdiado_Quando_FormaPagamentoCredito_Deve_UsarVencimentoDoCartao(
        [Frozen] DiaVencimentoCartao diaVencimento,
        [Frozen] Cartao cartao,
        Fixture fixture)
    {
        MesReferencia mesReferencia = MesReferencia.Criar(mes: 03, ano: 2026).Value;
        DateOnly vencimentoEsperado = new DateOnly(2026, 03, diaVencimento);
        fixture.Inject(FormaPagamento.Credito);
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        Result<Despesa> result = GeracaoDespesasDoMesService.GerarComPagamentoAdiado(despesaRecorrente, cartao, mesReferencia);

        result.Should().Succeed()
            .Which.Should().BeOfType<DespesaAdiada>()
            .Which.Pagamento.DataProjetada.Should().Be(vencimentoEsperado);
    }

    [Theory, DomainAutoData]
    public void GerarComPagamentoAdiado_Quando_FormaPagamentoCredito_Deve_GuardarOIdDoCartao(
        [Frozen] Cartao cartao,
        MesReferencia mesReferencia,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Credito);
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        Result<Despesa> result = GeracaoDespesasDoMesService.GerarComPagamentoAdiado(despesaRecorrente, cartao, mesReferencia);

        result.Should().Succeed()
            .Which.Should().BeOfType<DespesaAdiada>()
            .Which.IdCartao.Should().Be(cartao.Id);
    }

    [Theory, DomainAutoData]
    public void GerarComPagamentoAdiado_Quando_CreditoComCartaoDiferenteDoDaRecorrente_Deve_LancarExcecao(
        MesReferencia mesReferencia,
        Cartao outroCartao,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Credito);
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        Action act = () => GeracaoDespesasDoMesService.GerarComPagamentoAdiado(despesaRecorrente, outroCartao, mesReferencia);

        act.Should().ThrowExactly<ArgumentException>();
    }

    [Theory, DomainAutoData]
    public void GerarComPagamentoImediato_Quando_RecorrenteNoCredito_Deve_LancarExcecao(
        MesReferencia mesReferencia,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Credito);
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        Action act = () => GeracaoDespesasDoMesService.GerarComPagamentoImediato(despesaRecorrente, mesReferencia);

        act.Should().ThrowExactly<ArgumentException>();
    }

    [Theory]
    [InlineDomainAutoData(1)] // Pix
    [InlineDomainAutoData(3)] // Boleto
    public void GerarComPagamentoAdiado_Quando_CartaoEmRecorrenteSemCartao_Deve_LancarExcecao(
        int valorFormaPagamento,
        MesReferencia mesReferencia,
        Cartao cartao,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.FromValue(valorFormaPagamento));
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        Action act = () => GeracaoDespesasDoMesService.GerarComPagamentoAdiado(despesaRecorrente, cartao, mesReferencia);

        act.Should().ThrowExactly<ArgumentException>();
    }

    [Theory, DomainAutoData]
    public void GerarComPagamentoImediato_Quando_FormaPagamentoPix_Deve_RetornarDespesaSimplesDoUsuarioDaRecorrente(
        [Frozen] DiaOcorrenciaRecorrente diaOcorrencia,
        Fixture fixture)
    {
        MesReferencia mesReferencia = MesReferencia.Criar(mes: 03, ano: 2026).Value;
        DateOnly dataOcorrenciaEsperada = new DateOnly(2026, 03, diaOcorrencia);
        fixture.Inject(FormaPagamento.Pix);
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        Result<Despesa> result = GeracaoDespesasDoMesService.GerarComPagamentoImediato(despesaRecorrente, mesReferencia);

        DespesaSimples despesa = result.Should().Succeed()
            .Which.Should().BeOfType<DespesaSimples>().Subject;
        despesa.IdUsuario.Should().Be(despesaRecorrente.IdUsuario);
        despesa.DataOcorrencia.Should().Be(dataOcorrenciaEsperada);
    }

    [Theory, DomainAutoData]
    public void GerarComPagamentoImediato_Quando_FormaPagamentoBoleto_Deve_RetornarDespesaSimples(
        [Frozen] DiaOcorrenciaRecorrente diaOcorrencia,
        Fixture fixture)
    {
        MesReferencia mesReferencia = MesReferencia.Criar(mes: 03, ano: 2026).Value;
        DateOnly dataOcorrenciaEsperada = new DateOnly(2026, 03, diaOcorrencia);
        fixture.Inject(FormaPagamento.Boleto);
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        Result<Despesa> result = GeracaoDespesasDoMesService.GerarComPagamentoImediato(despesaRecorrente, mesReferencia);

        DespesaSimples despesa = result.Should().Succeed()
            .Which.Should().BeOfType<DespesaSimples>().Subject;
        despesa.DataOcorrencia.Should().Be(dataOcorrenciaEsperada);
    }

    [Theory, DomainAutoData]
    public void GerarComPagamentoImediato_Quando_FormaPagamentoPix_Deve_RetornarDespesaPendenteDaRecorrente(
        MesReferencia mesReferencia,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Pix);
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        Result<Despesa> result = GeracaoDespesasDoMesService.GerarComPagamentoImediato(despesaRecorrente, mesReferencia);

        DespesaSimples despesa = result.Should().Succeed()
            .Which.Should().BeOfType<DespesaSimples>().Subject;
        despesa.IdDespesaRecorrente.Should().Be(despesaRecorrente.Id);
        despesa.Pagamento.Status.Should().Be(StatusPagamento.Pendente);
        despesa.Pagamento.DataProjetada.Should().Be(despesa.DataOcorrencia);
        despesa.Pagamento.DataEfetiva.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void GerarComPagamentoAdiado_Quando_FormaPagamentoCredito_Deve_GuardarARecorrente(
        [Frozen] Cartao cartao,
        MesReferencia mesReferencia,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Credito);
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        Result<Despesa> result = GeracaoDespesasDoMesService.GerarComPagamentoAdiado(despesaRecorrente, cartao, mesReferencia);

        result.Should().Succeed()
            .Which.IdDespesaRecorrente.Should().Be(despesaRecorrente.Id);
    }

    [Theory]
    // No próprio mês do pagamento.
    [InlineDomainAutoData(10, 20, 5, 3, 2026, 2026, 3)]
    // Um mês antes.
    [InlineDomainAutoData(10, 20, 11, 3, 2026, 2026, 2)]
    [InlineDomainAutoData(25, 5, 5, 4, 2026, 2026, 3)]
    [InlineDomainAutoData(15, 15, 15, 4, 2026, 2026, 3)]
    // Dois meses antes.
    [InlineDomainAutoData(25, 5, 26, 4, 2026, 2026, 2)]
    [InlineDomainAutoData(15, 15, 16, 4, 2026, 2026, 2)]
    // Na virada do ano.
    [InlineDomainAutoData(25, 5, 5, 1, 2027, 2026, 12)]
    [InlineDomainAutoData(25, 5, 26, 2, 2027, 2026, 12)]
    public void GerarComPagamentoAdiado_Deve_PorAOcorrenciaNaFaturaQueVenceNoMesDeReferencia(
        int diaFechamento,
        int diaVencimento,
        int diaOcorrencia,
        int mes,
        int ano,
        int anoOcorrenciaEsperado,
        int mesOcorrenciaEsperado,
        Fixture fixture)
    {
        MesReferencia mesReferencia = (MesReferencia)(mes, ano);
        fixture.Inject((DiaFechamentoCartao)diaFechamento);
        fixture.Inject((DiaVencimentoCartao)diaVencimento);
        fixture.Inject((DiaOcorrenciaRecorrente)diaOcorrencia);
        fixture.Inject(FormaPagamento.Credito);
        Cartao cartao = fixture.Freeze<Cartao>();
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        Result<Despesa> result = GeracaoDespesasDoMesService.GerarComPagamentoAdiado(despesaRecorrente, cartao, mesReferencia);

        DespesaAdiada despesa = result.Should().Succeed()
            .Which.Should().BeOfType<DespesaAdiada>().Subject;
        despesa.DataOcorrencia.Should().Be(new DateOnly(anoOcorrenciaEsperado, mesOcorrenciaEsperado, diaOcorrencia));
        despesa.MesReferencia.Should().Be(mesReferencia);
        despesa.Pagamento.DataProjetada.Should().Be(new DateOnly(ano, mes, diaVencimento));
    }

    private static void DeveTerGeradoApenasADespesaDe(DespesaRecorrente recorrente, Result<GeracaoDespesasDoMes> result)
    {
        GeracaoDespesasDoMes geracao = result.Should().Succeed().Which;
        geracao.Geradas.Should().ContainSingle().Which.IdDespesaRecorrente.Should().Be(recorrente.Id);
        geracao.SemCompra.Should().BeEmpty();
    }
}
