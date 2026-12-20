using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Importacoes.Eventos;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Infrastructure.Persistence.Outbox;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.AdicionarCartao;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using CSharpFunctionalExtensions;
using System.Text.Json;

namespace ControleFinanceiro.WebApi.Tests.Importacoes;

/// <summary>
/// A importação da fatura pelo <see cref="ImportacaoFaturaAppService"/>, pela ponte <see cref="ImportacaoExtensions"/>,
/// com os cartões, os beneficiários e as categorias cadastrados pela API e o que foi gravado lido do banco.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class ImportacaoFaturaAppServiceTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public ImportacaoFaturaAppServiceTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Importar_Quando_FinaisEAliasesResolvidos_Deve_GravarUmaImportacaoPorCartaoEAsTransacoes(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);

        List<Cartao> cartoes = await _api.ObterTodosAsync(db => db.Cartoes);
        List<ImportacaoFatura> importacoes = await _api.ObterTodosAsync(db => db.Importacoes.OfType<ImportacaoFatura>());
        importacoes.Select(i => i.IdCartao).Should().BeEquivalentTo(cartoes.Select(c => c.Id));
        importacoes.Should().OnlyContain(i => i.Vencimento == fatura.Vencimento);

        List<TransacaoCartao> transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoCartao>());
        transacoes.Should()
            .HaveSameCount(fatura.Completa().Lancamentos)
            .And.OnlyContain(t => importacoes.Any(i => i.Id == t.IdImportacao && i.IdCartao == t.IdCartao));
        TransacaoCartao parcelada = transacoes.Should().ContainSingle(t => t.EhParcelada).Subject;
        parcelada.Parcela.Should().Be(fatura.Parcela);
        parcelada.CategoriaBanco.Should().Be(fatura.CompraParcelada.CategoriaBanco);
        Cartao principal = cartoes.Single(c => c.EhPrincipal);
        importacoes.Single(i => i.IdCartao == principal.Id).PagamentosAnteriores.Should().Equal(fatura.PagamentoFaturaAnterior);
        importacoes.Where(i => i.IdCartao != principal.Id).Should().OnlyContain(i => i.PagamentosAnteriores.Count == 0);
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_PrincipalSemComprasNaFatura_Deve_GravarAImportacaoDeleSoComOPagamentoAnterior(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverPendenciasFaturaAsync(idUsuario, fatura.Completa());
        Fatura soVirtual = fatura.ApenasLancamentosFinal(fatura.SufixoVirtual);

        await _api.ImportarFaturaComSucessoAsync(idUsuario, soVirtual);

        Cartao principal = (await _api.ObterTodosAsync(db => db.Cartoes)).Single(c => c.EhPrincipal);
        principal.Sufixo.Should().Be(fatura.SufixoFisico);
        ImportacaoFatura importacaoPrincipal = (await _api.ObterTodosAsync(db => db.Importacoes.OfType<ImportacaoFatura>()))
            .Should().ContainSingle(i => i.IdCartao == principal.Id).Subject;
        importacaoPrincipal.Lidas.Should().Be(0);
        importacaoPrincipal.PagamentosAnteriores.Should().Equal(fatura.PagamentoFaturaAnterior);
        (await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoCartao>())).Should().NotContain(t => t.IdCartao == principal.Id);
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_PagamentoAnteriorSemPrincipalNoBanco_Deve_FalharSemGravar(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        AdicionarCartaoRequest cartao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Fatura soFisico = fatura.ApenasLancamentosFinal(fatura.SufixoFisico);
        await _api.AdicionarCartaoAsync(
            idUsuario,
            cartao with { Banco = fatura.Banco, Sufixo = fatura.SufixoFisico, Papel = PapelCartao.Adicional });
        await _api.ResolverBeneficiariosFaturaAsync(idUsuario, soFisico);
        await _api.ResolverCategoriasFaturaAsync(idUsuario, soFisico);

        Result<FaturaImportadaDto, Erro> importacao = await _api.ImportarFaturaAsync(idUsuario, soFisico);

        importacao.Should().FailWith(ErroCartaoPrincipalNaoDefinido.Instancia);
        await _api.DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Importar_Deve_GravarUmaMensagemPendentePorCartaoImportado(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);

        List<ImportacaoFatura> importacoes = await _api.ObterTodosAsync(db => db.Importacoes.OfType<ImportacaoFatura>());
        List<MensagemOutbox> mensagens = await _api.ObterTodosAsync(db => db.MensagensOutbox.Where(m => m.Tipo == "fatura-cartao-importada"));
        mensagens.Should().AllSatisfy(m =>
        {
            m.FoiProcessada.Should().BeFalse();
            m.Falhas.Should().Be(0);
            m.UltimoErro.Should().BeNull();
        });
        mensagens.Select(m => JsonSerializer.Deserialize<FaturaCartaoImportadaEvent>(m.Conteudo)).Should().BeEquivalentTo(
            importacoes.Select(i => new FaturaCartaoImportadaEvent(IdUsuario.From(idUsuario), i.Id, i.IdCartao)));
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_FaturaSemPagamentoAnterior_Deve_AvisarEGravar(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Fatura semPagamento = fatura.SemPagamentoFaturaAnterior();
        await _api.ResolverPendenciasFaturaAsync(idUsuario, semPagamento);

        FaturaImportadaDto importada = await _api.ImportarFaturaComSucessoAsync(idUsuario, semPagamento);

        importada.PagamentoFaturaAnterior.Should().FailWith(
            "A fatura não traz o pagamento da fatura anterior: se não é a primeira fatura do cartão, confira se a fonte mudou a forma do lançamento.");
        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().HaveSameCount(semPagamento.Lancamentos);
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_CartaoCadastradoComOutroDiaVencimento_Deve_AvisarDoCicloSemMudarOVencimentoCadastrado(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        AdicionarCartaoRequest cartao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        // O dia seguinte ao do vencimento da fatura, ou o primeiro quando ela vence no último dia cadastrável: nos dois, o
        // vencimento fica fora da tolerância do ciclo do cartão, que só aceita a fatura que vence no dia dele ou depois.
        DiaVencimentoCartao diaForaCiclo = (DiaVencimentoCartao)(fatura.Vencimento.Value.Day % DiaVencimentoCartao.Maximo + 1);
        Guid idCartao = await _api.AdicionarCartaoAsync(
            idUsuario,
            cartao with { Banco = fatura.Banco, Sufixo = fatura.SufixoFisico, DiaVencimento = diaForaCiclo, Papel = PapelCartao.Principal });

        FaturaImportadaDto importada = await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);

        importada.VencimentoCicloCartoes.Should().FailWith(
            "O vencimento da fatura não fecha com o dia de vencimento cadastrado no cartão: confira a data do vencimento e o ciclo do cartão.");
        (await _api.ObterTodosAsync(db => db.Cartoes))
            .Single(c => c.Id == IdCartao.From(idCartao))
            .CicloFatura.DiaVencimento.Should().Be(diaForaCiclo);
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_FinalSemCartao_Deve_CriarOCartaoComOPapelDaFonteEOCicloDasFaturas(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        ReferenciaOpenFinance referencia)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Fatura completa = fatura.Completa();
        await _api.ResolverBeneficiariosFaturaAsync(idUsuario, completa);
        await _api.ResolverCategoriasFaturaAsync(idUsuario, completa);
        SufixoCartao sufixoPrincipal = completa.Sufixos[0];
        CartaoOpenFinance cartaoOpenFinance = CartaoOpenFinance.Criar(completa.Banco, referencia, sufixoPrincipal, completa.Sufixos.Skip(1));

        Result<FaturaImportadaDto, Erro> importacao = await _api.ImportarFaturaAsync(idUsuario, cartaoOpenFinance, faturasCartao: [], completa);

        importacao.Should().Succeed();
        List<Cartao> cartoes = await _api.ObterTodosAsync(db => db.Cartoes);
        cartoes.Select(c => c.Sufixo).Should().BeEquivalentTo(completa.Sufixos);
        cartoes.Should().OnlyContain(c =>
            c.CicloFatura == CicloFatura.Criar((DiaVencimentoCartao)fatura.Vencimento.Value.Day, (DiaFechamentoCartao)fatura.Fechamento.Day)
            && c.OrigemCicloFatura == OrigemCicloFatura.OpenFinance
            && c.OrigemPapel == OrigemPapelCartao.OpenFinance);
        cartoes.Single(c => c.Sufixo == sufixoPrincipal).Papel.Should().Be(PapelCartao.Principal);
        cartoes.Where(c => c.Sufixo != sufixoPrincipal).Should().OnlyContain(c => c.Papel == PapelCartao.Adicional);
    }

    // A troca passa pela EX_cartoes_principal_banco, verificada no fim da transação: o novo principal e o anterior são
    // gravados no mesmo commit da importação.
    [Theory, ApiAutoData]
    public async Task Importar_Quando_PrincipalDaFonteMuda_Deve_GravarOAnteriorComoSubstituido(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        ReferenciaOpenFinance referencia)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Fatura completa = fatura.Completa();
        await _api.ResolverBeneficiariosFaturaAsync(idUsuario, completa);
        await _api.ResolverCategoriasFaturaAsync(idUsuario, completa);
        SufixoCartao sufixoAnterior = completa.Sufixos[0];
        SufixoCartao sufixoNovo = completa.Sufixos[1];
        await _api.ImportarFaturaAsync(
            idUsuario,
            CartaoOpenFinance.Criar(completa.Banco, referencia, sufixoAnterior, completa.Sufixos.Skip(1)),
            faturasCartao: [],
            completa);

        Result<FaturaImportadaDto, Erro> importacao = await _api.ImportarFaturaAsync(
            idUsuario,
            CartaoOpenFinance.Criar(completa.Banco, referencia, sufixoNovo, completa.Sufixos.Skip(2)),
            faturasCartao: [],
            completa);

        importacao.Should().Succeed();
        List<Cartao> cartoes = await _api.ObterTodosAsync(db => db.Cartoes);
        cartoes.Single(c => c.Sufixo == sufixoAnterior).Papel.Should().Be(PapelCartao.Substituido);
        cartoes.Single(c => c.Sufixo == sufixoNovo).Papel.Should().Be(PapelCartao.Principal);
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_CategoriaBancoSemAliasDoUsuario_Deve_FalharSemGravar(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest cadastroOutroUsuario,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idOutroUsuario = await _api.CadastrarUsuarioAsync(cadastroOutroUsuario);
        Fatura completa = fatura.Completa();
        await _api.ResolverCategoriasFaturaAsync(idOutroUsuario, completa);
        await _api.ResolverCartoesFaturaAsync(idUsuario, completa);
        await _api.ResolverBeneficiariosFaturaAsync(idUsuario, completa);

        Result<FaturaImportadaDto, Erro> importacao = await _api.ImportarFaturaAsync(idUsuario, completa);

        importacao.Should().FailWith(ErroCategoriasBancoNaoResolvidas.Instancia);
        await _api.DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_BeneficiarioSemAlias_Deve_GravarAsTransacoesSemDespesa(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Fatura completa = fatura.Completa();
        await _api.ResolverCartoesFaturaAsync(idUsuario, completa);
        await _api.ResolverCategoriasFaturaAsync(idUsuario, completa);

        await _api.ImportarFaturaComSucessoAsync(idUsuario, completa);

        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().HaveSameCount(completa.Lancamentos);
        (await _api.ObterTodosAsync(db => db.Despesas)).Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_BeneficiariosSemAlias_Deve_ContarOsTextosQueAsPendenciasListam(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        PendenciasFaturaDto pendencias = await _api.ListarPendenciasFaturaAsync(idUsuario, fatura.Completa());

        FaturaImportadaDto importada = await _api.ImportarFaturaSemBeneficiariosAsync(idUsuario, fatura);

        importada.BeneficiariosSemAlias.Should().Be(pendencias.Beneficiarios.Count);
    }

    // A fatura seguinte, com o vencimento em outro mês, não muda o que já foi gravado: só a transação nova pega o mês dela.
    [Theory, ApiAutoData]
    public async Task Importar_Quando_FaturaSeguinteComOutroVencimento_Deve_ManterOMesDasTransacoesJaGravadas(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);

        await _api.ImportarFaturaComSucessoAsync(idUsuario, fatura.NaFaturaSeguinte());

        List<TransacaoCartao> transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoCartao>());
        transacoes.Should().ContainSingle(t => t.Parcela == fatura.ParcelaSeguinte)
            .Which.MesVencimentoFatura.Should().Be(fatura.MesVencimento.Posterior());
        transacoes.Where(t => t.Parcela != fatura.ParcelaSeguinte).Should()
            .HaveSameCount(fatura.Completa().Lancamentos)
            .And.OnlyContain(t => t.MesVencimentoFatura == fatura.MesVencimento);
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_ReimportaAMesmaFatura_Deve_ManterAsTransacoesERegistrarANovaImportacao(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);
        Fatura completa = fatura.Completa();

        FaturaImportadaDto reimportada = await _api.ImportarFaturaComSucessoAsync(idUsuario, completa);

        reimportada.Cartoes.Should().OnlyContain(c => c.Novas == 0);
        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().HaveSameCount(completa.Lancamentos);
        const int importacoesPorCartao = 2;
        (await _api.ObterTodosAsync(db => db.Importacoes)).Should().HaveCount(importacoesPorCartao * FaturaDeTeste.QuantidadeCartoes);
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_ParcelaSeguinteNaFaturaSeguinte_Deve_GravarUmaTransacaoNovaSemMudarADespesaParcelada(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);
        Pagamento[] pagamentosAntes = ObterPagamentos((await _api.ObterParceladasAsync()).Single());

        await _api.ImportarFaturaComSucessoAsync(idUsuario, fatura.ComParcelaSeguinte());

        List<TransacaoCartao> transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoCartao>());
        transacoes.Should().HaveCount(fatura.Completa().Lancamentos.Count + 1);
        transacoes.Where(t => t.EhParcelada).Select(t => t.Parcela).Should().BeEquivalentTo([fatura.Parcela, fatura.ParcelaSeguinte]);
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Should().ContainSingle().Subject;
        ObterPagamentos(despesa).Should().Equal(pagamentosAntes);
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_CompraParcelada_Deve_CriarADespesaParceladaComAsParcelas(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);

        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Should().ContainSingle().Subject;
        Cartao fisico = (await _api.ObterTodosAsync(db => db.Cartoes)).Single(c => c.Sufixo == fatura.SufixoFisico);
        Beneficiario beneficiario = (await _api.ObterTodosAsync(db => db.Beneficiarios))
            .Single(b => b.PossuiAlias(fatura.CompraParcelada.AliasTextoBeneficiario!));
        CategoriaDespesa categoria = (await _api.ObterTodosAsync(db => db.Categorias))
            .Single(c => c.PossuiAlias(fatura.CompraParcelada.AliasCategoriaBanco!));
        despesa.IdCartao.Should().Be(fisico.Id);
        despesa.IdBeneficiario.Should().Be(beneficiario.Id);
        despesa.IdCategoria.Should().Be(categoria.Id);
        despesa.DataOcorrencia.Should().Be(fatura.CompraParcelada.Data);
        despesa.Parcelas.Select(p => p.NumeroParcela).Should().BeEquivalentTo(Enumerable.Range(start: 1, count: fatura.Parcela.Total));
        despesa.Parcelas
            .Where(p => p.Pagamento.EstaPago)
            .Select(p => p.NumeroParcela)
            .Should()
            .BeEquivalentTo(Enumerable.Range(start: 1, count: fatura.Parcela.QuantidadeParcelasAnteriores));
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_Reimportacao_Deve_NaoDuplicarAsDespesas(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);

        await _api.ImportarFaturaComSucessoAsync(idUsuario, fatura.Completa());

        (await _api.ObterParceladasAsync()).Should().ContainSingle();
        (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>())).Should().HaveSameCount(fatura.ComprasAVista);
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_ComprasParceladasGemeas_Deve_CriarUmaDespesaParaCada(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Fatura comGemea = fatura.ComCompraParceladaGemea();
        await _api.ResolverPendenciasFaturaAsync(idUsuario, comGemea);

        await _api.ImportarFaturaComSucessoAsync(idUsuario, comGemea);

        (await _api.ObterParceladasAsync()).Should()
            .HaveSameCount(comGemea.LancamentosCartao(fatura.SufixoFisico).Where(l => l == fatura.CompraParcelada));
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_DoisUsuariosComAMesmaFatura_Deve_CriarUmaDespesaParaCada(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest cadastroOutroUsuario,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idOutroUsuario = await _api.CadastrarUsuarioAsync(cadastroOutroUsuario);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);

        await _api.ResolverEImportarFaturaAsync(idOutroUsuario, fatura);

        (await _api.ObterParceladasAsync()).Select(d => d.IdUsuario).Should()
            .BeEquivalentTo([IdUsuario.From(idUsuario), IdUsuario.From(idOutroUsuario)]);
    }

    [Theory, ApiAutoData]
    public async Task Importar_Deve_CriarUmaAdiadaCobradaEPendenteParaCadaCompraAVista(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);

        List<TransacaoCartao> transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoCartao>());
        List<DespesaAdiada> adiadas = await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>());
        adiadas
            .Select(d => transacoes.Single(t => t.Id == d.Cobranca!.IdTransacao).Descricao)
            .Should()
            .BeEquivalentTo(fatura.ComprasAVista.Select(c => c.Descricao));
        adiadas.Should().AllSatisfy(adiada =>
        {
            TransacaoCartao compra = transacoes.Single(t => t.Id == adiada.Cobranca!.IdTransacao);
            adiada.Cobranca.Should().Be(new Cobranca(compra.Id, compra.ValorAbsoluto));
            adiada.Pagamento.Status.Should().Be(StatusPagamento.Pendente);
            adiada.Pagamento.DataProjetada.Should().Be(fatura.Vencimento);
        });
    }

    // Uma fatura tem um vencimento só (#191): a mesma fatura com outra data no mesmo mês é recusada, e o que a primeira
    // importação gravou fica como estava.
    [Theory, ApiAutoData]
    public async Task Importar_Quando_MesmaFaturaComOutroVencimentoNoMesmoMes_Deve_FalharSemGravar(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);

        Result<FaturaImportadaDto, Erro> importacao = await _api.ImportarFaturaAsync(idUsuario, fatura.ComVencimentoEmpurrado());

        importacao.Should().FailWith(ErroFaturaJaImportadaComOutroVencimento.Instancia);
        (await _api.ObterTodosAsync(db => db.Importacoes.OfType<ImportacaoFatura>())).Should()
            .HaveCount(FaturaDeTeste.QuantidadeCartoes)
            .And.OnlyContain(i => i.Vencimento == fatura.Vencimento);
        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().HaveSameCount(fatura.Completa().Lancamentos);
    }

    // Os cartões vencem no dia do vencimento da fatura, e o banco o empurrou alguns dias: a adiada e a parcela da fatura
    // vencem na data exata, e as parcelas que não estão nela, no dia do cartão.
    [Theory, ApiAutoData]
    public async Task Importar_Quando_VencimentoEmpurradoPeloBanco_Deve_CriarAsDespesasDaFaturaNaDataExata(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverPendenciasFaturaAsync(idUsuario, fatura.Completa());

        await _api.ImportarFaturaComSucessoAsync(idUsuario, fatura.ComVencimentoEmpurrado());

        DespesaAdiada adiada = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        adiada.Pagamento.DataProjetada.Should().Be(fatura.VencimentoEmpurrado);
        ParcelaDespesa[] parcelas = (await _api.ObterParceladasAsync()).Single().Parcelas.ToArray();
        parcelas.Single(p => p.NumeroParcela == fatura.Parcela.Numero).Pagamento.DataProjetada.Should().Be(fatura.VencimentoEmpurrado);
        parcelas
            .Where(p => p.NumeroParcela != fatura.Parcela.Numero)
            .Should()
            .OnlyContain(p => p.Pagamento.DataProjetada.Day == fatura.Vencimento.Value.Day);
    }

    private static Pagamento[] ObterPagamentos(DespesaParcelada despesa) =>
        despesa.Parcelas.OrderBy(p => p.NumeroParcela).Select(p => p.Pagamento).ToArray();
}
