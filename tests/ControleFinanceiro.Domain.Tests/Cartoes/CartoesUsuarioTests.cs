using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Cartoes.Eventos;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Cartoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Cartoes;

public sealed class CartoesUsuarioTests
{
    [Theory, DomainAutoData]
    public void Construtor_Quando_CartaoDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, Cartao cartaoOutroUsuario)
    {
        Action act = () => _ = new CartoesUsuario(idUsuario, [cartaoOutroUsuario]);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartoes");
    }

    [Theory, DomainAutoData]
    public void Construtor_Quando_BancoESufixoRepetidos_Deve_LancarExcecao(Cartao cartao)
    {
        Cartao cartaoRepetido = cartao.OutroFinal(cartao.Sufixo);

        Action act = () => _ = new CartoesUsuario(cartao.IdUsuario, [cartao, cartaoRepetido]);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("cartoes")
            .WithMessage("Um banco tem mais de um cartão com o mesmo final.*");
    }

    [Theory, DomainAutoData]
    public void Construtor_Quando_BancoComDoisPrincipais_Deve_LancarExcecao(Cartao principal, SufixoCartao outroSufixo)
    {
        Cartao outroPrincipal = principal.OutroFinal(outroSufixo);
        principal.MontarCartoesUsuario().AlterarPapel(principal, PapelCartao.Principal);
        outroPrincipal.MontarCartoesUsuario().AlterarPapel(outroPrincipal, PapelCartao.Principal);

        Action act = () => _ = new CartoesUsuario(principal.IdUsuario, [principal, outroPrincipal]);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("cartoes")
            .WithMessage("Um banco tem mais de um cartão principal.*");
    }

    [Theory, DomainAutoData]
    public void Construtor_Quando_PrincipaisEmBancosDiferentes_Deve_ReunirOsCartoes(Cartao principal)
    {
        Cartao principalOutroBanco = principal.EmOutroBanco();
        principal.MontarCartoesUsuario().AlterarPapel(principal, PapelCartao.Principal);
        principalOutroBanco.MontarCartoesUsuario().AlterarPapel(principalOutroBanco, PapelCartao.Principal);

        CartoesUsuario result = new(principal.IdUsuario, [principal, principalOutroBanco]);

        result.Should().Equal(principal, principalOutroBanco);
    }

    [Theory, DomainAutoData]
    public void ConferirDono_Quando_OutroUsuario_Deve_LancarExcecao(Cartao cartao, IdUsuario outroUsuario)
    {
        CartoesUsuario sut = cartao.MontarCartoesUsuario();

        Action act = () => sut.ConferirDono(outroUsuario, "cartoesUsuario");

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartoesUsuario");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_PrimeiroCartao_Deve_CriarOCartaoDoUsuarioNaColecao(
        IdUsuario idUsuario,
        Banco banco,
        SufixoCartao sufixo,
        CicloFatura cicloFatura,
        PapelCartao papel)
    {
        CartoesUsuario sut = new(idUsuario, cartoes: []);

        Result<Cartao, Erro> result = sut.Criar(banco, sufixo, cicloFatura, papel);

        Cartao cartao = result.Should().Succeed().Subject;
        cartao.IdUsuario.Should().Be(idUsuario);
        cartao.Banco.Should().Be(banco);
        cartao.Sufixo.Should().Be(sufixo);
        cartao.CicloFatura.Should().Be(cicloFatura);
        cartao.OrigemCicloFatura.Should().Be(OrigemCicloFatura.Usuario);
        cartao.Papel.Should().Be(papel);
        cartao.OrigemPapel.Should().Be(OrigemPapelCartao.Usuario);
        sut.Should().Equal(cartao);
        sut.Criados.Should().Equal(cartao);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SufixoRepetidoNoMesmoBanco_Deve_RetornarFalha(
        [Frozen] Banco banco,
        [Frozen] SufixoCartao sufixo,
        Cartao existente,
        CicloFatura cicloFatura,
        PapelCartao papel)
    {
        CartoesUsuario sut = existente.MontarCartoesUsuario();

        Result<Cartao, Erro> result = sut.Criar(banco, sufixo, cicloFatura, papel);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroCartaoJaCadastrado>()
            .Which.Descricao.Should().Be($"O usuário já tem um cartão {banco.Name} com final {sufixo}.");
        sut.Should().Equal(existente);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_MesmoSufixoEmOutroBanco_Deve_CriarOCartao(
        [Frozen] SufixoCartao sufixo,
        Cartao existente,
        CicloFatura cicloFatura,
        PapelCartao papel)
    {
        Banco outroBanco = Banco.List.First(b => b != existente.Banco);

        Result<Cartao, Erro> result = existente.MontarCartoesUsuario().Criar(outroBanco, sufixo, cicloFatura, papel);

        result.Should().Succeed().Which.Banco.Should().Be(outroBanco);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_PrincipalNoBancoComPrincipalVigente_Deve_SubstituirOPrincipalVigente(
        [Frozen] Banco banco,
        Cartao vigente,
        SufixoCartao sufixo,
        CicloFatura cicloFatura)
    {
        CartoesUsuario sut = vigente.MontarCartoesUsuario();
        sut.AlterarPapel(vigente, PapelCartao.Principal);

        Result<Cartao, Erro> result = sut.Criar(banco, sufixo, cicloFatura, PapelCartao.Principal);

        result.Should().Succeed().Which.Papel.Should().Be(PapelCartao.Principal);
        vigente.Papel.Should().Be(PapelCartao.Substituido);
        vigente.OrigemPapel.Should().Be(OrigemPapelCartao.Usuario);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_PrincipalEmOutroBanco_Deve_ManterOPrincipalDoOutroBanco(
        Cartao principalOutroBanco,
        SufixoCartao sufixo,
        CicloFatura cicloFatura)
    {
        CartoesUsuario sut = principalOutroBanco.MontarCartoesUsuario();
        sut.AlterarPapel(principalOutroBanco, PapelCartao.Principal);
        Banco banco = Banco.List.First(b => b != principalOutroBanco.Banco);

        sut.Criar(banco, sufixo, cicloFatura, PapelCartao.Principal);

        principalOutroBanco.Papel.Should().Be(PapelCartao.Principal);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SufixoRepetidoEPrincipal_Deve_ManterOPrincipalVigente(
        [Frozen] Banco banco,
        [Frozen] SufixoCartao sufixo,
        Cartao vigente,
        CicloFatura cicloFatura)
    {
        CartoesUsuario sut = vigente.MontarCartoesUsuario();
        sut.AlterarPapel(vigente, PapelCartao.Principal);

        sut.Criar(banco, sufixo, cicloFatura, PapelCartao.Principal);

        vigente.Papel.Should().Be(PapelCartao.Principal);
    }

    [Theory, DomainAutoData]
    public void AlterarPapel_Quando_Principal_Deve_SubstituirOPrincipalVigenteDoBanco(Cartao vigente, SufixoCartao sufixo)
    {
        Cartao cartao = vigente.OutroFinal(sufixo);
        CartoesUsuario sut = vigente.MontarCartoesUsuario(cartao);
        sut.AlterarPapel(vigente, PapelCartao.Principal);

        sut.AlterarPapel(cartao, PapelCartao.Principal);

        cartao.Papel.Should().Be(PapelCartao.Principal);
        cartao.OrigemPapel.Should().Be(OrigemPapelCartao.Usuario);
        vigente.Papel.Should().Be(PapelCartao.Substituido);
    }

    [Theory, DomainAutoData]
    public void AlterarPapel_Quando_PrincipalVigenteViraPrincipal_Deve_ContinuarPrincipal(Cartao vigente)
    {
        CartoesUsuario sut = vigente.MontarCartoesUsuario();
        sut.AlterarPapel(vigente, PapelCartao.Principal);

        sut.AlterarPapel(vigente, PapelCartao.Principal);

        vigente.Papel.Should().Be(PapelCartao.Principal);
    }

    [Theory, DomainAutoData]
    public void AlterarPapel_Quando_NaoPrincipal_Deve_ManterOPrincipalVigente(Cartao vigente, SufixoCartao sufixo)
    {
        Cartao cartao = vigente.OutroFinal(sufixo);
        CartoesUsuario sut = vigente.MontarCartoesUsuario(cartao);
        sut.AlterarPapel(vigente, PapelCartao.Principal);

        sut.AlterarPapel(cartao, PapelCartao.Virtual);

        cartao.Papel.Should().Be(PapelCartao.Virtual);
        cartao.OrigemPapel.Should().Be(OrigemPapelCartao.Usuario);
        vigente.Papel.Should().Be(PapelCartao.Principal);
    }

    [Theory, DomainAutoData]
    public void AlterarPapel_Quando_CartaoForaDaColecao_Deve_LancarExcecao(Cartao cartao, SufixoCartao outroSufixo, PapelCartao papel)
    {
        Cartao foraDaColecao = cartao.OutroFinal(outroSufixo);
        CartoesUsuario sut = cartao.MontarCartoesUsuario();

        Action act = () => sut.AlterarPapel(foraDaColecao, papel);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartao");
    }

    [Theory, DomainAutoData]
    public void AlterarCicloFatura_Quando_FinaisDaMesmaFaturaDaFonte_Deve_TrocarOCicloEAOrigemEmTodos(
        IdUsuario idUsuario,
        FaturaOpenFinance fatura,
        ReferenciaOpenFinance referencia,
        SufixoCartao sufixoPrincipal,
        CicloFatura outroCiclo)
    {
        CartaoOpenFinance cartaoOpenFinance = CartaoOpenFinance.Criar(fatura.Banco, referencia, sufixoPrincipal, sufixosAdicionais: []);
        CartoesUsuario sut = new(idUsuario, cartoes: []);
        sut.ObterOuCriarCartoesFatura(cartaoOpenFinance, fatura, CicloFatura.Estimar([fatura]));

        sut.AlterarCicloFatura(sut.ObterDoFinal(fatura.Banco, sufixoPrincipal).Value, outroCiclo);

        sut.Should().HaveCountGreaterThan(1).And.AllSatisfy(c =>
        {
            c.CicloFatura.Should().Be(outroCiclo);
            c.OrigemCicloFatura.Should().Be(OrigemCicloFatura.Usuario);
        });
    }

    [Theory, DomainAutoData]
    public void AlterarCicloFatura_Quando_OutroBancoOuOutroCiclo_Deve_ManterOCicloDeles(
        Cartao cartao,
        SufixoCartao outroSufixo,
        CicloFatura outroCiclo,
        CicloFatura novoCiclo)
    {
        Cartao cartaoOutroBanco = cartao.EmOutroBanco();
        Cartao cartaoOutroCiclo = cartao.OutroFinal(outroSufixo, outroCiclo);
        CicloFatura cicloAntes = cartao.CicloFatura;
        CartoesUsuario sut = cartao.MontarCartoesUsuario(cartaoOutroBanco, cartaoOutroCiclo);

        sut.AlterarCicloFatura(cartao, novoCiclo);

        cartao.CicloFatura.Should().Be(novoCiclo);
        cartaoOutroBanco.CicloFatura.Should().Be(cicloAntes);
        cartaoOutroCiclo.CicloFatura.Should().Be(outroCiclo);
    }

    [Theory, DomainAutoData]
    public void AlterarCicloFatura_Quando_CicloMuda_Deve_RegistrarUmEventoPorFinalDaMesmaFatura(
        Cartao cartao,
        SufixoCartao outroSufixo,
        CicloFatura novoCiclo)
    {
        Cartao outroFinal = cartao.OutroFinal(outroSufixo);
        CartoesUsuario sut = cartao.MontarCartoesUsuario(outroFinal);

        sut.AlterarCicloFatura(cartao, novoCiclo);

        cartao.Eventos.Should().Equal(new CicloFaturaCartaoAlteradoEvent(cartao.IdUsuario, cartao.Id));
        outroFinal.Eventos.Should().Equal(new CicloFaturaCartaoAlteradoEvent(outroFinal.IdUsuario, outroFinal.Id));
    }

    [Theory, DomainAutoData]
    public void AlterarCicloFatura_Quando_MesmoCiclo_Deve_NaoRegistrarEventoEGravarAOrigemUsuario(Cartao cartao)
    {
        CartoesUsuario sut = cartao.MontarCartoesUsuario();

        sut.AlterarCicloFatura(cartao, cartao.CicloFatura);

        cartao.Eventos.Should().BeEmpty();
        cartao.OrigemCicloFatura.Should().Be(OrigemCicloFatura.Usuario);
    }

    [Theory, DomainAutoData]
    public void AlterarCicloFatura_Quando_CartaoForaDaColecao_Deve_LancarExcecao(Cartao cartao, SufixoCartao outroSufixo, CicloFatura ciclo)
    {
        Cartao foraDaColecao = cartao.OutroFinal(outroSufixo);
        CartoesUsuario sut = cartao.MontarCartoesUsuario();

        Action act = () => sut.AlterarCicloFatura(foraDaColecao, ciclo);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartao");
    }

    [Theory, DomainAutoData]
    public void ListarCicloFaturaAConfirmar_Quando_CiclosPadraoFonteEUsuario_Deve_ListarOsPadraoEFontePorBancoEFinal(
        IdUsuario idUsuario,
        ReferenciaOpenFinance referencia,
        LancamentoCartao lancamento,
        CicloFatura cicloFonte,
        CicloFatura cicloUsuario)
    {
        SufixoCartao finalUsuario = (SufixoCartao)"0000";
        SufixoCartao finalMenor = (SufixoCartao)"1111";
        SufixoCartao finalMaior = (SufixoCartao)"2222";
        CartoesUsuario sut = new(idUsuario, cartoes: []);
        sut.ObterOuCriarCartoesFatura(SemFinais(Banco.C6, referencia), FaturaCom(Banco.C6, lancamento, finalMaior), CicloCartoesNovos);
        sut.ObterOuCriarCartoesFatura(
            SemFinais(Banco.C6, referencia),
            FaturaCom(Banco.C6, lancamento, finalMenor),
            new CicloEstimado(cicloFonte, OrigemCicloFatura.OpenFinance));
        sut.ObterOuCriarCartoesFatura(SemFinais(Banco.MercadoPago, referencia), FaturaCom(Banco.MercadoPago, lancamento, finalMaior), CicloCartoesNovos);
        sut.Criar(Banco.C6, finalUsuario, cicloUsuario, PapelCartao.AClassificar);

        IReadOnlyList<Cartao> result = sut.ListarCicloFaturaAConfirmar();

        // O C6 vem depois do Mercado Pago, pelo código do banco, embora criado antes.
        result.Select(c => (c.Banco, c.Sufixo)).Should().Equal(
            (Banco.MercadoPago, finalMaior),
            (Banco.C6, finalMenor),
            (Banco.C6, finalMaior));
    }

    [Theory, DomainAutoData]
    public void Obter_Quando_CartaoNaColecao_Deve_RetornarOCartao(Cartao cartao, SufixoCartao outroSufixo)
    {
        CartoesUsuario sut = cartao.MontarCartoesUsuario(cartao.OutroFinal(outroSufixo));

        Maybe<Cartao> result = sut.Obter(cartao.Id);

        result.Should().HaveValue(cartao);
    }

    [Theory, DomainAutoData]
    public void Obter_Quando_CartaoForaDaColecao_Deve_RetornarVazio(Cartao cartao, IdCartao idOutroCartao)
    {
        CartoesUsuario sut = cartao.MontarCartoesUsuario();

        Maybe<Cartao> result = sut.Obter(idOutroCartao);

        result.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void Indexador_Quando_CartaoNaColecao_Deve_RetornarOCartao(Cartao cartao, SufixoCartao outroSufixo)
    {
        CartoesUsuario sut = cartao.OutroFinal(outroSufixo).MontarCartoesUsuario(cartao);

        Cartao result = sut[cartao.Id];

        result.Should().Be(cartao);
    }

    [Theory, DomainAutoData]
    public void Indexador_Quando_CartaoForaDaColecao_Deve_LancarExcecao(Cartao cartao, IdCartao idOutroCartao)
    {
        CartoesUsuario sut = cartao.MontarCartoesUsuario();

        Action act = () => _ = sut[idOutroCartao];

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("id")
            .WithMessage("O agregado não está na coleção.*");
    }

    [Theory, DomainAutoData]
    public void ObterPrincipal_Quando_BancoComPrincipal_Deve_RetornarOPrincipal(Cartao vigente, SufixoCartao sufixo)
    {
        Cartao adicional = vigente.OutroFinal(sufixo);
        CartoesUsuario sut = adicional.MontarCartoesUsuario(vigente);
        sut.AlterarPapel(vigente, PapelCartao.Principal);

        Maybe<Cartao> result = sut.ObterPrincipal(vigente.Banco);

        result.Should().HaveValue(vigente);
    }

    [Theory, DomainAutoData]
    public void ObterPrincipal_Quando_PrincipalSoEmOutroBanco_Deve_RetornarVazio(Cartao vigente)
    {
        CartoesUsuario sut = vigente.MontarCartoesUsuario();
        sut.AlterarPapel(vigente, PapelCartao.Principal);
        Banco outroBanco = Banco.List.First(banco => banco != vigente.Banco);

        Maybe<Cartao> result = sut.ObterPrincipal(outroBanco);

        result.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void ObterOuCriarCartoesFatura_Quando_FinaisComCartao_Deve_DevolverOsCartoesSemCriar(
        Cartao primeiro,
        SufixoCartao outroSufixo,
        ReferenciaOpenFinance referencia,
        LancamentoCartao lancamento)
    {
        Cartao segundo = primeiro.OutroFinal(outroSufixo);
        CartoesUsuario sut = segundo.MontarCartoesUsuario(primeiro);
        FaturaOpenFinance fatura = FaturaCom(primeiro.Banco, lancamento, primeiro.Sufixo, segundo.Sufixo, primeiro.Sufixo);

        Result<CartoesFatura, Erro> result = sut.ObterOuCriarCartoesFatura(SemFinais(primeiro.Banco, referencia), fatura, CicloCartoesNovos);

        result.Should().Succeed().Which.Cartoes.Should().Equal(primeiro, segundo);
        sut.Criados.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void ObterOuCriarCartoesFatura_Quando_FinalSemCartao_Deve_CriarComOCicloRecebido(
        IdUsuario idUsuario,
        Banco banco,
        SufixoCartao sufixo,
        ReferenciaOpenFinance referencia,
        LancamentoCartao lancamento,
        CicloFatura ciclo)
    {
        CartoesUsuario sut = new(idUsuario, cartoes: []);
        CicloEstimado cicloCartoesNovos = new(ciclo, OrigemCicloFatura.OpenFinance);

        Result<CartoesFatura, Erro> result = sut.ObterOuCriarCartoesFatura(SemFinais(banco, referencia), FaturaCom(banco, lancamento, sufixo), cicloCartoesNovos);

        Cartao criado = sut.Criados.Should().ContainSingle().Subject;
        result.Should().Succeed().Which.Cartoes.Should().Equal(criado);
        sut.Should().Equal(criado);
        criado.IdUsuario.Should().Be(idUsuario);
        criado.Sufixo.Should().Be(sufixo);
        criado.CicloFatura.Should().Be(ciclo);
        criado.OrigemCicloFatura.Should().Be(OrigemCicloFatura.OpenFinance);
        criado.Papel.Should().Be(PapelCartao.AClassificar);
        criado.OrigemPapel.Should().Be(OrigemPapelCartao.OpenFinance);
    }

    [Theory, DomainAutoData]
    public void ObterOuCriarCartoesFatura_Quando_PrincipalDaFonteSemCompra_Deve_CriarOPrincipalForaDosCartoesDaFatura(
        IdUsuario idUsuario,
        Banco banco,
        SufixoCartao sufixoPrincipal,
        SufixoCartao sufixoAdicional,
        ReferenciaOpenFinance referencia,
        LancamentoCartao lancamento)
    {
        CartoesUsuario sut = new(idUsuario, cartoes: []);
        CartaoOpenFinance fonte = CartaoOpenFinance.Criar(banco, referencia, sufixoPrincipal, [sufixoAdicional]);

        Result<CartoesFatura, Erro> result = sut.ObterOuCriarCartoesFatura(fonte, FaturaCom(banco, lancamento, sufixoAdicional), CicloCartoesNovos);

        Cartao adicional = result.Should().Succeed().Which.Cartoes.Should().ContainSingle().Subject;
        adicional.Papel.Should().Be(PapelCartao.Adicional);
        Cartao principal = sut.ObterPrincipal(banco).Value;
        principal.Sufixo.Should().Be(sufixoPrincipal);
        sut.Criados.Should().BeEquivalentTo([adicional, principal]);
    }

    [Theory, DomainAutoData]
    public void ObterOuCriarCartoesFatura_Quando_PrincipalDaFonteMuda_Deve_SubstituirOPrincipalAnterior(
        IdUsuario idUsuario,
        Banco banco,
        SufixoCartao sufixoAnterior,
        SufixoCartao sufixoNovo,
        ReferenciaOpenFinance referencia,
        LancamentoCartao lancamento)
    {
        CartoesUsuario sut = new(idUsuario, cartoes: []);
        Cartao anterior = sut
            .ObterOuCriarCartoesFatura(ComPrincipal(banco, referencia, sufixoAnterior), FaturaCom(banco, lancamento, sufixoAnterior), CicloCartoesNovos)
            .Value
            .Cartoes[0];

        Result<CartoesFatura, Erro> result = sut.ObterOuCriarCartoesFatura(
            ComPrincipal(banco, referencia, sufixoNovo),
            FaturaCom(banco, lancamento, sufixoAnterior, sufixoNovo),
            CicloCartoesNovos);

        result.Should().Succeed().Which.Cartoes[1].Papel.Should().Be(PapelCartao.Principal);
        anterior.Papel.Should().Be(PapelCartao.Substituido);
        anterior.OrigemPapel.Should().Be(OrigemPapelCartao.OpenFinance);
    }

    [Theory, DomainAutoData]
    public void ObterOuCriarCartoesFatura_Quando_PrincipalDefinidoPeloUsuario_Deve_ManterOPrincipalEClassificarOFinalDaFonte(
        Cartao principalUsuario,
        SufixoCartao sufixo,
        ReferenciaOpenFinance referencia,
        LancamentoCartao lancamento)
    {
        CartoesUsuario sut = principalUsuario.MontarCartoesUsuario();
        sut.AlterarPapel(principalUsuario, PapelCartao.Principal);

        Result<CartoesFatura, Erro> result = sut.ObterOuCriarCartoesFatura(
            ComPrincipal(principalUsuario.Banco, referencia, sufixo),
            FaturaCom(principalUsuario.Banco, lancamento, sufixo),
            CicloCartoesNovos);

        result.Should().Succeed().Which.Cartoes.Should().ContainSingle().Which.Papel.Should().Be(PapelCartao.AClassificar);
        principalUsuario.Papel.Should().Be(PapelCartao.Principal);
    }

    [Theory, DomainAutoData]
    public void ObterOuCriarCartoesFatura_Quando_PapelDefinidoPeloUsuario_Deve_ManterOPapel(
        Cartao cartao,
        ReferenciaOpenFinance referencia,
        LancamentoCartao lancamento)
    {
        CartoesUsuario sut = cartao.MontarCartoesUsuario();
        sut.AlterarPapel(cartao, PapelCartao.Virtual);
        CartaoOpenFinance fonte = CartaoOpenFinance.Criar(cartao.Banco, referencia, sufixoPrincipal: null, [cartao.Sufixo]);

        sut.ObterOuCriarCartoesFatura(fonte, FaturaCom(cartao.Banco, lancamento, cartao.Sufixo), CicloCartoesNovos);

        cartao.Papel.Should().Be(PapelCartao.Virtual);
        cartao.OrigemPapel.Should().Be(OrigemPapelCartao.Usuario);
    }

    [Theory, DomainAutoData]
    public void ObterOuCriarCartoesFatura_Quando_FonteDizAdicionalDeCartaoAClassificar_Deve_VirarAdicional(
        IdUsuario idUsuario,
        Banco banco,
        SufixoCartao sufixo,
        ReferenciaOpenFinance referencia,
        LancamentoCartao lancamento)
    {
        CartoesUsuario sut = new(idUsuario, cartoes: []);
        FaturaOpenFinance fatura = FaturaCom(banco, lancamento, sufixo);
        Cartao cartao = sut.ObterOuCriarCartoesFatura(SemFinais(banco, referencia), fatura, CicloCartoesNovos).Value.Cartoes[0];
        CartaoOpenFinance fonte = CartaoOpenFinance.Criar(banco, referencia, sufixoPrincipal: null, [sufixo]);

        sut.ObterOuCriarCartoesFatura(fonte, fatura, CicloCartoesNovos);

        cartao.Papel.Should().Be(PapelCartao.Adicional);
        cartao.OrigemPapel.Should().Be(OrigemPapelCartao.OpenFinance);
    }

    [Theory, DomainAutoData]
    public void ObterOuCriarCartoesFatura_Quando_PagamentoAnteriorEPrincipalSemCompra_Deve_IncluirOPrincipalNoFim(
        Cartao principal,
        SufixoCartao sufixoAdicional,
        ReferenciaOpenFinance referencia,
        LancamentoCartao lancamento,
        PagamentoFaturaAnterior pagamento)
    {
        Cartao adicional = principal.OutroFinal(sufixoAdicional);
        CartoesUsuario sut = principal.MontarCartoesUsuario(adicional);
        sut.AlterarPapel(principal, PapelCartao.Principal);
        FaturaOpenFinance fatura = FaturaCom(principal.Banco, [pagamento], lancamento, sufixoAdicional);

        Result<CartoesFatura, Erro> result = sut.ObterOuCriarCartoesFatura(SemFinais(principal.Banco, referencia), fatura, CicloCartoesNovos);

        CartoesFatura cartoes = result.Should().Succeed().Subject;
        cartoes.Cartoes.Should().Equal(adicional, principal);
        cartoes.GuardaPagamentoAnterior(principal).Should().BeTrue();
        cartoes.GuardaPagamentoAnterior(adicional).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void ObterOuCriarCartoesFatura_Quando_PagamentoAnteriorEPrincipalComCompra_Deve_NaoRepetirOPrincipal(
        Cartao principal,
        ReferenciaOpenFinance referencia,
        LancamentoCartao lancamento,
        PagamentoFaturaAnterior pagamento)
    {
        CartoesUsuario sut = principal.MontarCartoesUsuario();
        sut.AlterarPapel(principal, PapelCartao.Principal);
        FaturaOpenFinance fatura = FaturaCom(principal.Banco, [pagamento], lancamento, principal.Sufixo);

        Result<CartoesFatura, Erro> result = sut.ObterOuCriarCartoesFatura(SemFinais(principal.Banco, referencia), fatura, CicloCartoesNovos);

        result.Should().Succeed().Which.Cartoes.Should().Equal(principal);
    }

    [Theory, DomainAutoData]
    public void ObterOuCriarCartoesFatura_Quando_PagamentoAnteriorSemPrincipal_Deve_RetornarFalha(
        Cartao cartao,
        ReferenciaOpenFinance referencia,
        LancamentoCartao lancamento,
        PagamentoFaturaAnterior pagamento)
    {
        CartoesUsuario sut = cartao.MontarCartoesUsuario();
        sut.AlterarPapel(cartao, PapelCartao.Adicional);
        FaturaOpenFinance fatura = FaturaCom(cartao.Banco, [pagamento], lancamento, cartao.Sufixo);

        Result<CartoesFatura, Erro> result = sut.ObterOuCriarCartoesFatura(SemFinais(cartao.Banco, referencia), fatura, CicloCartoesNovos);

        result.Should().Fail().Which.Should().BeSameAs(ErroCartaoPrincipalNaoDefinido.Instancia);
    }

    [Theory, DomainAutoData]
    public void ObterOuCriarCartoesFatura_Quando_SemPagamentoAnterior_Deve_NenhumCartaoGuardarOPagamento(
        Cartao cartao,
        ReferenciaOpenFinance referencia,
        LancamentoCartao lancamento)
    {
        CartoesUsuario sut = cartao.MontarCartoesUsuario();
        sut.AlterarPapel(cartao, PapelCartao.Principal);

        Result<CartoesFatura, Erro> result = sut.ObterOuCriarCartoesFatura(
            SemFinais(cartao.Banco, referencia),
            FaturaCom(cartao.Banco, lancamento, cartao.Sufixo),
            CicloCartoesNovos);

        result.Should().Succeed().Which.GuardaPagamentoAnterior(cartao).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void ObterOuCriarCartoesFatura_Quando_ContaCartaoDeOutroBanco_Deve_LancarExcecao(
        Cartao cartao,
        ReferenciaOpenFinance referencia,
        LancamentoCartao lancamento)
    {
        Banco outroBanco = Banco.List.First(b => b != cartao.Banco);
        CartoesUsuario sut = cartao.MontarCartoesUsuario();

        Action act = () => sut.ObterOuCriarCartoesFatura(SemFinais(outroBanco, referencia), FaturaCom(cartao.Banco, lancamento, cartao.Sufixo), CicloCartoesNovos);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartaoOpenFinance");
    }

    // O principal não tem compra e entra pelo pagamento da fatura anterior; o final sem cartão fica de fora, sem ser criado.
    [Theory, DomainAutoData]
    public void ListarCadastradosFatura_Quando_PagamentoAnterior_Deve_ListarOsFinaisCadastradosEOPrincipalSemCriar(
        Cartao principal,
        SufixoCartao sufixoAdicional,
        SufixoCartao sufixoSemCartao,
        LancamentoCartao lancamento,
        PagamentoFaturaAnterior pagamento)
    {
        Cartao adicional = principal.OutroFinal(sufixoAdicional);
        CartoesUsuario sut = principal.MontarCartoesUsuario(adicional);
        sut.AlterarPapel(principal, PapelCartao.Principal);
        FaturaOpenFinance fatura = FaturaCom(principal.Banco, [pagamento], lancamento, sufixoAdicional, sufixoSemCartao);

        IReadOnlyList<Cartao> result = sut.ListarCadastradosFatura(fatura);

        result.Should().BeEquivalentTo([adicional, principal]);
        sut.Criados.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void ListarCadastradosFatura_Quando_SemPagamentoAnterior_Deve_DeixarOPrincipalSemCompraDeFora(
        Cartao principal,
        SufixoCartao sufixoAdicional,
        LancamentoCartao lancamento)
    {
        Cartao adicional = principal.OutroFinal(sufixoAdicional);
        CartoesUsuario sut = principal.MontarCartoesUsuario(adicional);
        sut.AlterarPapel(principal, PapelCartao.Principal);
        FaturaOpenFinance fatura = FaturaCom(principal.Banco, lancamento, sufixoAdicional);

        IReadOnlyList<Cartao> result = sut.ListarCadastradosFatura(fatura);

        result.Should().Equal(adicional);
    }

    // O outro final não tem compra na fatura e entra por ter o mesmo ciclo do que tem.
    [Theory, DomainAutoData]
    public void ObterFaturaCartao_Deve_JuntarOsFinaisDaMesmaFaturaComOVencimentoLido(
        Cartao cartao,
        SufixoCartao outroSufixo,
        VencimentoFatura vencimento,
        LancamentoCartao lancamento)
    {
        Cartao outroFinal = cartao.OutroFinal(outroSufixo);
        CartoesUsuario sut = cartao.MontarCartoesUsuario(outroFinal, cartao.EmOutroBanco());

        FaturaCartao result = sut.ObterFaturaCartao(cartao.FaturaCom(vencimento, lancamento));

        result.Cartoes.Should().BeEquivalentTo([cartao.Id, outroFinal.Id]);
        result.Vencimento.Should().Be(vencimento);
    }

    [Theory, DomainAutoData]
    public void ObterDoFinal_Quando_CartaoDoFinalNoMesmoBanco_Deve_RetornarOCartao(
        [Frozen] Banco banco,
        [Frozen] SufixoCartao sufixo,
        Cartao existente)
    {
        Maybe<Cartao> result = existente.MontarCartoesUsuario().ObterDoFinal(banco, sufixo);

        result.Should().HaveValue(existente);
    }

    [Theory, DomainAutoData]
    public void ObterDoFinal_Quando_MesmoFinalEmOutroBanco_Deve_RetornarVazio([Frozen] SufixoCartao sufixo, Cartao existente)
    {
        Banco outroBanco = Banco.List.First(b => b != existente.Banco);

        Maybe<Cartao> result = existente.MontarCartoesUsuario().ObterDoFinal(outroBanco, sufixo);

        result.Should().HaveNoValue();
    }

    private static readonly VencimentoFatura VencimentoFatura = (VencimentoFatura)new DateOnly(2026, 05, 10);
    private static readonly CicloEstimado CicloCartoesNovos = new(CicloFatura.Padrao, OrigemCicloFatura.Padrao);

    /// <summary>A conta-cartão da fonte que não diz o papel de nenhum final.</summary>
    private static CartaoOpenFinance SemFinais(Banco banco, ReferenciaOpenFinance referencia) =>
        CartaoOpenFinance.Criar(banco, referencia, sufixoPrincipal: null, sufixosAdicionais: []);

    private static CartaoOpenFinance ComPrincipal(Banco banco, ReferenciaOpenFinance referencia, SufixoCartao sufixoPrincipal) =>
        CartaoOpenFinance.Criar(banco, referencia, sufixoPrincipal, sufixosAdicionais: []);

    /// <summary>A fatura com a compra em cada final, sem pagamento da fatura anterior.</summary>
    private static FaturaOpenFinance FaturaCom(Banco banco, LancamentoCartao lancamento, params SufixoCartao[] sufixos) =>
        FaturaCom(banco, pagamentosAnteriores: [], lancamento, sufixos);

    private static FaturaOpenFinance FaturaCom(
        Banco banco,
        PagamentoFaturaAnterior[] pagamentosAnteriores,
        LancamentoCartao lancamento,
        params SufixoCartao[] sufixos)
    {
        return FaturaOpenFinance
            .Criar(
                banco,
                VencimentoFatura,
                fechamento: null,
                totalCobrado: null,
                sufixos.Select(sufixo => LancamentoFatura.Criar(lancamento, sufixo)),
                pagamentosAnteriores)
            .Value;
    }
}
