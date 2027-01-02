using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Beneficiarios.Eventos;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Beneficiarios;
using ControleFinanceiro.Tests.Shared.Transacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Beneficiarios;

public sealed class BeneficiariosUsuarioTests
{
    [Theory, DomainAutoData]
    public void Construtor_Quando_NomeRepetido_Deve_ReunirNaOrdem(
        [Frozen] IdUsuario idUsuario,
        [Frozen] TextoObrigatorio nome,
        Beneficiario beneficiario,
        Beneficiario beneficiarioMesmoNome)
    {
        BeneficiariosUsuario result = new(idUsuario, [beneficiario, beneficiarioMesmoNome]);

        result.Should().Equal(beneficiario, beneficiarioMesmoNome);
        result.Should().OnlyContain(b => b.Nome == nome);
    }

    [Theory, DomainAutoData]
    public void Construtor_Quando_BeneficiarioDeOutroUsuario_Deve_LancarExcecao(
        IdUsuario idUsuario,
        Beneficiario beneficiarioOutroUsuario)
    {
        Action act = () => _ = new BeneficiariosUsuario(idUsuario, [beneficiarioOutroUsuario]);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("beneficiarios")
            .WithMessage("A lista traz um item de outro usuário.*");
    }

    [Theory, DomainAutoData]
    public void Construtor_Quando_AliasRepetido_Deve_LancarExcecao(
        [Frozen] IdUsuario idUsuario,
        Beneficiario beneficiario,
        Fixture fixture)
    {
        Alias mesmoAlias = (Alias)beneficiario.Aliases[0].Alias.TextoOriginal.ToUpperInvariant();
        fixture.Inject(mesmoAlias);
        Beneficiario beneficiarioMesmoAlias = fixture.Create<Beneficiario>();

        Action act = () => _ = new BeneficiariosUsuario(idUsuario, [beneficiario, beneficiarioMesmoAlias]);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("beneficiarios")
            .WithMessage("Um alias está em mais de um beneficiário.*");
    }

    [Theory, DomainAutoData]
    public void ConferirDono_Quando_MesmoUsuario_Deve_NaoLancarExcecao(Beneficiario beneficiario)
    {
        BeneficiariosUsuario sut = beneficiario.MontarBeneficiariosUsuario();

        Action act = () => sut.ConferirDono(beneficiario.IdUsuario, nomeParametro: "beneficiariosUsuario");

        act.Should().NotThrow();
    }

    [Theory, DomainAutoData]
    public void ConferirDono_Quando_OutroUsuario_Deve_LancarExcecao(Beneficiario beneficiario, IdUsuario idOutroUsuario)
    {
        BeneficiariosUsuario sut = beneficiario.MontarBeneficiariosUsuario();

        Action act = () => sut.ConferirDono(idOutroUsuario, nomeParametro: "beneficiariosUsuario");

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("beneficiariosUsuario")
            .WithMessage("A coleção é de outro usuário.*");
    }

    [Theory, DomainAutoData]
    public void Obter_Quando_BeneficiarioDaColecao_Deve_RetornarOBeneficiario(
        [Frozen] IdUsuario idUsuario,
        Beneficiario outroBeneficiario,
        Beneficiario beneficiario)
    {
        BeneficiariosUsuario sut = new(idUsuario, [outroBeneficiario, beneficiario]);

        Maybe<Beneficiario> result = sut.Obter(beneficiario.Id);

        result.Should().HaveValue(beneficiario);
    }

    [Theory, DomainAutoData]
    public void Obter_Quando_BeneficiarioForaDaColecao_Deve_RetornarVazio(
        Beneficiario beneficiario,
        IdBeneficiario idBeneficiarioForaColecao)
    {
        BeneficiariosUsuario sut = beneficiario.MontarBeneficiariosUsuario();

        Maybe<Beneficiario> result = sut.Obter(idBeneficiarioForaColecao);

        result.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void Indexador_Quando_BeneficiarioDaColecao_Deve_RetornarOBeneficiario(
        [Frozen] IdUsuario idUsuario,
        Beneficiario outroBeneficiario,
        Beneficiario beneficiario)
    {
        BeneficiariosUsuario sut = new(idUsuario, [outroBeneficiario, beneficiario]);

        Beneficiario result = sut[beneficiario.Id];

        result.Should().Be(beneficiario);
    }

    [Theory, DomainAutoData]
    public void Indexador_Quando_BeneficiarioForaDaColecao_Deve_LancarExcecao(
        Beneficiario beneficiario,
        IdBeneficiario idBeneficiarioForaColecao)
    {
        BeneficiariosUsuario sut = beneficiario.MontarBeneficiariosUsuario();

        Action act = () => _ = sut[idBeneficiarioForaColecao];

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("id")
            .WithMessage("O agregado não está na coleção.*");
    }

    [Theory, DomainAutoData]
    public void ObterDoAlias_Quando_BeneficiarioTemOAlias_Deve_DevolverOBeneficiario(
        [Frozen] IdUsuario idUsuario,
        Beneficiario beneficiario,
        Fixture fixture)
    {
        fixture.Inject((Alias)"Padaria São João");
        Beneficiario beneficiarioComAlias = fixture.Create<Beneficiario>();
        BeneficiariosUsuario sut = new(idUsuario, [beneficiario, beneficiarioComAlias]);

        Maybe<Beneficiario> result = sut.ObterDoAlias((Alias)"PADARIA  sao joao");

        result.Should().HaveValue(beneficiarioComAlias);
    }

    [Theory, DomainAutoData]
    public void ObterDoAlias_Quando_NenhumBeneficiarioTemOAlias_Deve_DevolverVazio(Beneficiario beneficiario, Alias aliasSemBeneficiario)
    {
        BeneficiariosUsuario sut = beneficiario.MontarBeneficiariosUsuario();

        Maybe<Beneficiario> result = sut.ObterDoAlias(aliasSemBeneficiario);

        result.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void ObterDoAlias_Quando_AliasNulo_Deve_DevolverVazio(Beneficiario beneficiario)
    {
        BeneficiariosUsuario sut = beneficiario.MontarBeneficiariosUsuario();

        Maybe<Beneficiario> result = sut.ObterDoAlias(alias: null);

        result.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void PossuiAlias_Quando_UmBeneficiarioTemOAlias_Deve_SerVerdadeiro(
        [Frozen] IdUsuario idUsuario,
        Beneficiario beneficiario,
        Fixture fixture)
    {
        fixture.Inject((Alias)"Padaria São João");
        Beneficiario beneficiarioComAlias = fixture.Create<Beneficiario>();
        BeneficiariosUsuario sut = new(idUsuario, [beneficiario, beneficiarioComAlias]);

        bool result = sut.PossuiAlias((Alias)"PADARIA  sao joao");

        result.Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void PossuiAlias_Quando_NenhumBeneficiarioTemOAlias_Deve_SerFalso(Beneficiario beneficiario, Alias aliasSemBeneficiario)
    {
        BeneficiariosUsuario sut = beneficiario.MontarBeneficiariosUsuario();

        bool result = sut.PossuiAlias(aliasSemBeneficiario);

        result.Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void ListarAliasesPendentes_Quando_SaidasNaConta_Deve_TrazerAsContrapartesNaOrdemDosLancamentos(
        IdUsuario idUsuario,
        LancamentoConta linha,
        LancamentoConta outraLinha,
        string primeira,
        string segunda)
    {
        LancamentoConta[] lancamentos =
        [
            linha.ComTextos(linha.Descricao, primeira).ComoSaida(),
            outraLinha.ComTextos(outraLinha.Descricao, segunda).ComoSaida(),
        ];
        BeneficiariosUsuario sut = new(idUsuario, beneficiarios: []);

        IReadOnlyList<Alias> result = sut.ListarAliasesPendentes(lancamentos);

        result.Select(a => a.TextoOriginal).Should().Equal(primeira, segunda);
    }

    [Theory, DomainAutoData]
    public void ListarAliasesPendentes_Quando_SaidasNoCartao_Deve_TrazerAsDescricoes(
        IdUsuario idUsuario,
        LancamentoCartao linha)
    {
        BeneficiariosUsuario sut = new(idUsuario, beneficiarios: []);

        IReadOnlyList<Alias> result = sut.ListarAliasesPendentes([linha.ComoSaida()]);

        result.Should().ContainSingle().Which.TextoOriginal.Should().Be(linha.Descricao);
    }

    [Theory, DomainAutoData]
    public void ListarAliasesPendentes_Quando_TextoRepetidoComOutraGrafia_Deve_TrazerUmSoComOTextoDaPrimeiraVez(
        IdUsuario idUsuario,
        LancamentoConta linha,
        LancamentoConta outraLinha)
    {
        LancamentoConta[] lancamentos =
        [
            linha.ComTextos(linha.Descricao, "Padaria São João").ComoSaida(),
            outraLinha.ComTextos(outraLinha.Descricao, "PADARIA  SAO JOAO").ComoSaida(),
        ];
        BeneficiariosUsuario sut = new(idUsuario, beneficiarios: []);

        IReadOnlyList<Alias> result = sut.ListarAliasesPendentes(lancamentos);

        result.Should().ContainSingle().Which.TextoOriginal.Should().Be("Padaria São João");
    }

    [Theory, DomainAutoData]
    public void ListarAliasesPendentes_Quando_TextoJaEAliasDeUmBeneficiario_Deve_DeixarDeFora(
        [Frozen] Alias alias,
        Beneficiario beneficiario,
        LancamentoConta linha)
    {
        LancamentoConta saida = linha.ComTextos(linha.Descricao, alias.TextoOriginal).ComoSaida();
        BeneficiariosUsuario sut = beneficiario.MontarBeneficiariosUsuario();

        IReadOnlyList<Alias> result = sut.ListarAliasesPendentes([saida]);

        result.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void ListarAliasesPendentes_Quando_Entrada_Deve_DeixarDeFora(IdUsuario idUsuario, LancamentoConta linha)
    {
        BeneficiariosUsuario sut = new(idUsuario, beneficiarios: []);

        IReadOnlyList<Alias> result = sut.ListarAliasesPendentes([linha.ComoEntrada()]);

        result.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void ListarAliasesPendentes_Quando_SaidaNaContaSemContraparte_Deve_DeixarDeFora(IdUsuario idUsuario, LancamentoConta linha)
    {
        LancamentoConta boleto = linha.ComTextos(linha.Descricao, contraparte: null).ComoSaida();
        BeneficiariosUsuario sut = new(idUsuario, beneficiarios: []);

        IReadOnlyList<Alias> result = sut.ListarAliasesPendentes([boleto]);

        result.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_BeneficiarioNovoComAlias_Deve_CriarOBeneficiarioDoUsuarioComOAlias(
        IdUsuario idUsuario,
        TextoObrigatorio nome,
        Alias alias)
    {
        BeneficiariosUsuario sut = new(idUsuario, beneficiarios: []);

        Result<IReadOnlyList<Beneficiario>, Erro> result = sut.Resolver([new BeneficiarioNovo(nome, alias)]);

        Beneficiario beneficiario = result.Should().Succeed().Which.Should().ContainSingle().Subject;
        beneficiario.IdUsuario.Should().Be(idUsuario);
        beneficiario.Nome.Should().Be(nome);
        AliasBeneficiario aliasBeneficiario = beneficiario.Aliases.Should().ContainSingle().Subject;
        aliasBeneficiario.Alias.Should().Be(alias);
        aliasBeneficiario.IdUsuario.Should().Be(idUsuario);
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_BeneficiarioNovoSemAlias_Deve_CriarOBeneficiarioSemAliases(IdUsuario idUsuario, TextoObrigatorio nome)
    {
        BeneficiariosUsuario sut = new(idUsuario, beneficiarios: []);

        Result<IReadOnlyList<Beneficiario>, Erro> result = sut.Resolver([new BeneficiarioNovo(nome, alias: null)]);

        result.Should().Succeed().Which.Should().ContainSingle().Which.Aliases.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_AliasEmBeneficiarioExistente_Deve_AdicionarOAliasSemCriarBeneficiario(Beneficiario existente, Alias alias)
    {
        BeneficiariosUsuario sut = existente.MontarBeneficiariosUsuario();

        Result<IReadOnlyList<Beneficiario>, Erro> result = sut.Resolver([new AliasBeneficiarioExistente(existente, alias)]);

        result.Should().Succeed().Which.Should().BeEmpty();
        existente.Aliases.Should().Contain(a => a.Alias == alias && a.IdUsuario == existente.IdUsuario);
        sut.Should().Equal(existente);
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_BeneficiarioJaPossuiOAlias_Deve_ManterUmAliasSo([Frozen] Alias alias, Beneficiario existente)
    {
        BeneficiariosUsuario sut = existente.MontarBeneficiariosUsuario();

        Result<IReadOnlyList<Beneficiario>, Erro> result = sut.Resolver([new AliasBeneficiarioExistente(existente, alias)]);

        result.Should().Succeed();
        existente.Aliases.Should().ContainSingle();
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_BeneficiarioNovoComAlias_Deve_RegistrarAliasBeneficiarioAdicionadoEvent(
        IdUsuario idUsuario,
        TextoObrigatorio nome,
        Alias alias)
    {
        BeneficiariosUsuario sut = new(idUsuario, beneficiarios: []);

        Result<IReadOnlyList<Beneficiario>, Erro> result = sut.Resolver([new BeneficiarioNovo(nome, alias)]);

        Beneficiario beneficiario = result.Should().Succeed().Which.Should().ContainSingle().Subject;
        beneficiario.Eventos.Should().Equal(new AliasBeneficiarioAdicionadoEvent(idUsuario, beneficiario.Id, alias.TextoOriginal));
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_BeneficiarioNovoSemAlias_Deve_FicarSemEventos(IdUsuario idUsuario, TextoObrigatorio nome)
    {
        BeneficiariosUsuario sut = new(idUsuario, beneficiarios: []);

        Result<IReadOnlyList<Beneficiario>, Erro> result = sut.Resolver([new BeneficiarioNovo(nome, alias: null)]);

        result.Should().Succeed().Which.Should().ContainSingle().Which.Eventos.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_AliasEmBeneficiarioExistente_Deve_RegistrarAliasBeneficiarioAdicionadoEvent(
        Beneficiario existente,
        Alias alias)
    {
        int eventosAntes = existente.Eventos.Count;
        BeneficiariosUsuario sut = existente.MontarBeneficiariosUsuario();

        sut.Resolver([new AliasBeneficiarioExistente(existente, alias)]);

        existente.Eventos
            .Skip(eventosAntes)
            .Should().Equal(new AliasBeneficiarioAdicionadoEvent(existente.IdUsuario, existente.Id, alias.TextoOriginal));
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_BeneficiarioJaPossuiOAlias_Deve_NaoRegistrarEvento([Frozen] Alias alias, Beneficiario existente)
    {
        int eventosAntes = existente.Eventos.Count;
        BeneficiariosUsuario sut = existente.MontarBeneficiariosUsuario();

        sut.Resolver([new AliasBeneficiarioExistente(existente, alias)]);

        existente.Eventos.Should().HaveCount(eventosAntes);
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_LoteMisto_Deve_AplicarTodosOsItens(
        Beneficiario existente,
        Alias aliasDoExistente,
        TextoObrigatorio nomeComAlias,
        Alias aliasDoNovo,
        TextoObrigatorio nomeSemAlias)
    {
        BeneficiariosUsuario sut = existente.MontarBeneficiariosUsuario();

        IItemLoteBeneficiarios[] lote =
        [
            new AliasBeneficiarioExistente(existente, aliasDoExistente),
            new BeneficiarioNovo(nomeComAlias, aliasDoNovo),
            new BeneficiarioNovo(nomeSemAlias, alias: null),
        ];

        Result<IReadOnlyList<Beneficiario>, Erro> result = sut.Resolver(lote);

        IReadOnlyList<Beneficiario> novos = result.Should().Succeed().Subject;
        novos.Select(b => b.Nome).Should().Equal(nomeComAlias, nomeSemAlias);
        novos[0].PossuiAlias(aliasDoNovo).Should().BeTrue();
        novos[1].Aliases.Should().BeEmpty();
        existente.PossuiAlias(aliasDoExistente).Should().BeTrue();
        sut.Should().Equal(existente, novos[0], novos[1]);
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_DoisNovosComOMesmoNome_Deve_CriarOsDois(Beneficiario existente)
    {
        BeneficiariosUsuario sut = existente.MontarBeneficiariosUsuario();

        Result<IReadOnlyList<Beneficiario>, Erro> result =
            sut.Resolver([new BeneficiarioNovo(existente.Nome, alias: null), new BeneficiarioNovo(existente.Nome, alias: null)]);

        IReadOnlyList<Beneficiario> novos = result.Should().Succeed().Subject;
        novos.Should().HaveCount(2).And.OnlyContain(b => b.Nome == existente.Nome);
        novos.Select(b => b.Id).Should().OnlyHaveUniqueItems().And.NotContain(existente.Id);
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_AliasDeOutroBeneficiarioDoUsuario_Deve_RetornarFalhaSemAlterarNada(
        [Frozen] IdUsuario idUsuario,
        Beneficiario beneficiarioComAlias,
        Beneficiario destino,
        TextoObrigatorio nomeBeneficiarioNovo,
        Alias aliasLivre)
    {
        AliasBeneficiario[] aliasesDestino = destino.Aliases.ToArray();
        BeneficiariosUsuario sut = new(idUsuario, [beneficiarioComAlias, destino]);

        IItemLoteBeneficiarios[] lote =
        [
            new BeneficiarioNovo(nomeBeneficiarioNovo, alias: null),
            new AliasBeneficiarioExistente(destino, aliasLivre),
            new AliasBeneficiarioExistente(destino, beneficiarioComAlias.Aliases[0].Alias),
        ];

        Result<IReadOnlyList<Beneficiario>, Erro> result = sut.Resolver(lote);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroAliasBeneficiarioJaAtribuido>()
            .Which.IdBeneficiario.Should().Be(beneficiarioComAlias.Id);
        destino.Aliases.Should().Equal(aliasesDestino);
        sut.Should().Equal(beneficiarioComAlias, destino);
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_BeneficiarioNovoComAliasDeExistente_Deve_RetornarFalhaSemIncluirONovo(
        Beneficiario existente,
        TextoObrigatorio nomeBeneficiarioNovo)
    {
        BeneficiariosUsuario sut = existente.MontarBeneficiariosUsuario();

        Result<IReadOnlyList<Beneficiario>, Erro> result =
            sut.Resolver([new BeneficiarioNovo(nomeBeneficiarioNovo, existente.Aliases[0].Alias)]);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroAliasBeneficiarioJaAtribuido>()
            .Which.IdBeneficiario.Should().Be(existente.Id);
        sut.Should().Equal(existente);
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_MesmoAliasParaDoisDestinosNoLote_Deve_RetornarFalha(
        IdUsuario idUsuario,
        TextoObrigatorio nome,
        TextoObrigatorio outroNome,
        Alias alias)
    {
        BeneficiariosUsuario sut = new(idUsuario, beneficiarios: []);

        Result<IReadOnlyList<Beneficiario>, Erro> result =
            sut.Resolver([new BeneficiarioNovo(nome, alias), new BeneficiarioNovo(outroNome, alias)]);

        result.Should().Fail().Which.Should().BeOfType<ErroAliasBeneficiarioJaAtribuido>();
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_MesmoAliasDuasVezesParaOMesmoDestino_Deve_ManterUmAliasSo(Beneficiario existente, Alias alias)
    {
        BeneficiariosUsuario sut = existente.MontarBeneficiariosUsuario();

        Result<IReadOnlyList<Beneficiario>, Erro> result =
            sut.Resolver([new AliasBeneficiarioExistente(existente, alias), new AliasBeneficiarioExistente(existente, alias)]);

        result.Should().Succeed();
        existente.Aliases.Should().ContainSingle(a => a.Alias == alias);
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_AliasRemovidoDeOutroBeneficiario_Deve_AtribuirAoNovoDestino(
        [Frozen] IdUsuario idUsuario,
        Beneficiario beneficiarioAntigo,
        Beneficiario destino)
    {
        Alias alias = beneficiarioAntigo.Aliases[0].Alias;
        BeneficiariosUsuario sut = new(idUsuario, [beneficiarioAntigo, destino]);
        beneficiarioAntigo.RemoverAlias(alias);

        Result<IReadOnlyList<Beneficiario>, Erro> result = sut.Resolver([new AliasBeneficiarioExistente(destino, alias)]);

        result.Should().Succeed();
        destino.PossuiAlias(alias).Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_ItemComBeneficiarioForaDaColecao_Deve_LancarExcecao(
        [Frozen] IdUsuario idUsuario,
        Beneficiario beneficiarioForaColecao,
        Alias alias)
    {
        BeneficiariosUsuario sut = new(idUsuario, beneficiarios: []);

        Action act = () => sut.Resolver([new AliasBeneficiarioExistente(beneficiarioForaColecao, alias)]);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("itens")
            .WithMessage("O agregado não está na coleção.*");
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_ItemDeTipoDesconhecido_Deve_LancarExcecao(IdUsuario idUsuario)
    {
        BeneficiariosUsuario sut = new(idUsuario, beneficiarios: []);

        Action act = () => sut.Resolver([new ItemDesconhecido()]);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("itens")
            .WithMessage("Item de lote desconhecido: ItemDesconhecido.*");
    }

    private sealed record ItemDesconhecido : IItemLoteBeneficiarios;
}
