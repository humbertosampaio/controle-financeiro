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
        Despesa despesaExistente = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoImediato(comDespesa, mesReferencia);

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
        Despesa despesaDeOutroUsuario = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoImediato(recorrenteDeOutroUsuario, mesReferencia);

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
        Despesa despesaDeOutroMes = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoImediato(recorrente, outroMes);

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

    private static void DeveTerGeradoApenasADespesaDe(DespesaRecorrente recorrente, Result<GeracaoDespesasDoMes> result)
    {
        GeracaoDespesasDoMes geracao = result.Should().Succeed().Which;
        geracao.Geradas.Should().ContainSingle().Which.IdDespesaRecorrente.Should().Be(recorrente.Id);
        geracao.SemCompra.Should().BeEmpty();
    }
}
