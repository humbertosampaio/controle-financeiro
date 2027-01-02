using AutoFixture;
using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Categorias;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Categorias;

public sealed class CategoriasUsuarioTests
{
    [Theory, DomainAutoData]
    public void Construtor_Quando_NomeRepetido_Deve_ReunirNaOrdem(
        [Frozen] IdUsuario idUsuario,
        [Frozen] TextoObrigatorio nome,
        CategoriaDespesa categoria,
        CategoriaDespesa categoriaMesmoNome)
    {
        CategoriasUsuario result = new(idUsuario, [categoria, categoriaMesmoNome]);

        result.Should().Equal(categoria, categoriaMesmoNome);
        result.Should().OnlyContain(c => c.PossuiNome(nome));
    }

    [Theory, DomainAutoData]
    public void Construtor_Quando_CategoriaDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, CategoriaDespesa categoriaOutroUsuario)
    {
        Action act = () => _ = new CategoriasUsuario(idUsuario, [categoriaOutroUsuario]);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("categorias")
            .WithMessage("A lista traz um item de outro usuário.*");
    }

    [Theory, DomainAutoData]
    public void Construtor_Quando_AliasRepetido_Deve_LancarExcecao(
        [Frozen] IdUsuario idUsuario,
        CategoriaDespesa categoria,
        Fixture fixture)
    {
        Alias mesmoAlias = (Alias)categoria.Aliases[0].Alias.TextoOriginal.ToUpperInvariant();
        fixture.Inject(mesmoAlias);
        CategoriaDespesa categoriaMesmoAlias = fixture.Create<CategoriaDespesa>();

        Action act = () => _ = new CategoriasUsuario(idUsuario, [categoria, categoriaMesmoAlias]);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("categorias")
            .WithMessage("Um alias está em mais de uma categoria.*");
    }

    [Theory, DomainAutoData]
    public void ConferirDono_Quando_OutroUsuario_Deve_LancarExcecao(CategoriaDespesa categoria, IdUsuario idOutroUsuario)
    {
        CategoriasUsuario sut = categoria.MontarCategoriasUsuario();

        Action act = () => sut.ConferirDono(idOutroUsuario, nomeParametro: "categoriasUsuario");

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("categoriasUsuario")
            .WithMessage("A coleção é de outro usuário.*");
    }

    [Theory, DomainAutoData]
    public void Obter_Quando_CategoriaDaColecao_Deve_RetornarACategoria(
        [Frozen] IdUsuario idUsuario,
        CategoriaDespesa outraCategoria,
        CategoriaDespesa categoria)
    {
        CategoriasUsuario sut = new(idUsuario, [outraCategoria, categoria]);

        Maybe<CategoriaDespesa> result = sut.Obter(categoria.Id);

        result.Should().HaveValue(categoria);
    }

    [Theory, DomainAutoData]
    public void Obter_Quando_CategoriaForaDaColecao_Deve_RetornarVazio(CategoriaDespesa categoria, IdCategoriaDespesa idCategoriaForaColecao)
    {
        CategoriasUsuario sut = categoria.MontarCategoriasUsuario();

        Maybe<CategoriaDespesa> result = sut.Obter(idCategoriaForaColecao);

        result.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_CategoriaNovaComAlias_Deve_CriarACategoriaDoUsuarioComOAlias(
        IdUsuario idUsuario,
        TextoObrigatorio nome,
        Alias alias)
    {
        CategoriasUsuario sut = new(idUsuario, categorias: []);

        Result<IReadOnlyList<CategoriaDespesa>, Erro> result = sut.Resolver([new CategoriaNova(nome, alias)]);

        CategoriaDespesa categoria = result.Should().Succeed().Which.Should().ContainSingle().Subject;
        categoria.IdUsuario.Should().Be(idUsuario);
        categoria.Nome.Should().Be(nome);
        AliasCategoria aliasCategoria = categoria.Aliases.Should().ContainSingle().Subject;
        aliasCategoria.Alias.Should().Be(alias);
        aliasCategoria.IdUsuario.Should().Be(idUsuario);
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_CategoriaNovaSemAlias_Deve_CriarACategoriaSemAliases(IdUsuario idUsuario, TextoObrigatorio nome)
    {
        CategoriasUsuario sut = new(idUsuario, categorias: []);

        Result<IReadOnlyList<CategoriaDespesa>, Erro> result = sut.Resolver([new CategoriaNova(nome, alias: null)]);

        result.Should().Succeed().Which.Should().ContainSingle().Which.Aliases.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_AliasEmCategoriaExistente_Deve_AdicionarOAliasSemCriarCategoria(CategoriaDespesa existente, Alias alias)
    {
        CategoriasUsuario sut = existente.MontarCategoriasUsuario();

        Result<IReadOnlyList<CategoriaDespesa>, Erro> result = sut.Resolver([new AliasCategoriaExistente(existente, alias)]);

        result.Should().Succeed().Which.Should().BeEmpty();
        existente.Aliases.Should().Contain(a => a.Alias == alias && a.IdUsuario == existente.IdUsuario);
        sut.Should().Equal(existente);
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_CategoriaJaPossuiOAlias_Deve_ManterUmAliasSo([Frozen] Alias alias, CategoriaDespesa existente)
    {
        CategoriasUsuario sut = existente.MontarCategoriasUsuario();

        Result<IReadOnlyList<CategoriaDespesa>, Erro> result = sut.Resolver([new AliasCategoriaExistente(existente, alias)]);

        result.Should().Succeed();
        existente.Aliases.Should().ContainSingle();
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_LoteMisto_Deve_AplicarTodosOsItens(
        CategoriaDespesa existente,
        Alias aliasDaExistente,
        TextoObrigatorio nomeComAlias,
        Alias aliasDaNova,
        TextoObrigatorio nomeSemAlias)
    {
        CategoriasUsuario sut = existente.MontarCategoriasUsuario();

        IItemLoteCategorias[] lote =
        [
            new AliasCategoriaExistente(existente, aliasDaExistente),
            new CategoriaNova(nomeComAlias, aliasDaNova),
            new CategoriaNova(nomeSemAlias, alias: null),
        ];

        Result<IReadOnlyList<CategoriaDespesa>, Erro> result = sut.Resolver(lote);

        IReadOnlyList<CategoriaDespesa> novas = result.Should().Succeed().Subject;
        novas.Select(c => c.Nome).Should().Equal(nomeComAlias, nomeSemAlias);
        novas[0].PossuiAlias(aliasDaNova).Should().BeTrue();
        novas[1].Aliases.Should().BeEmpty();
        existente.PossuiAlias(aliasDaExistente).Should().BeTrue();
        sut.Should().Equal(existente, novas[0], novas[1]);
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_NomeDeCategoriaExistenteComOutraCaixa_Deve_RetornarFalha(CategoriaDespesa existente)
    {
        TextoObrigatorio mesmoNome = (TextoObrigatorio)existente.Nome.Value.ToUpperInvariant();
        CategoriasUsuario sut = existente.MontarCategoriasUsuario();

        Result<IReadOnlyList<CategoriaDespesa>, Erro> result = sut.Resolver([new CategoriaNova(mesmoNome, alias: null)]);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroCategoriaJaCadastrada>()
            .Which.IdCategoria.Should().Be(existente.Id);
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_DuasCategoriasNovasComOMesmoNome_Deve_RetornarFalhaSemIncluirNenhuma(
        IdUsuario idUsuario,
        TextoObrigatorio nome)
    {
        CategoriasUsuario sut = new(idUsuario, categorias: []);

        Result<IReadOnlyList<CategoriaDespesa>, Erro> result =
            sut.Resolver([new CategoriaNova(nome, alias: null), new CategoriaNova(nome, alias: null)]);

        result.Should().Fail().Which.Should().BeOfType<ErroCategoriaJaCadastrada>();
        sut.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_NomeOutros_Deve_RetornarFalha(IdUsuario idUsuario)
    {
        CategoriaDespesa outros = CategoriaDespesa.CriarOutros(idUsuario);
        CategoriasUsuario sut = outros.MontarCategoriasUsuario();

        Result<IReadOnlyList<CategoriaDespesa>, Erro> result =
            sut.Resolver([new CategoriaNova(CategoriaDespesa.NomeOutros, alias: null)]);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroCategoriaJaCadastrada>()
            .Which.IdCategoria.Should().Be(outros.Id);
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_AliasDeOutraCategoriaDoUsuario_Deve_RetornarFalhaSemAlterarNada(
        [Frozen] IdUsuario idUsuario,
        CategoriaDespesa categoriaComAlias,
        CategoriaDespesa destino,
        TextoObrigatorio nomeCategoriaNova,
        Alias aliasLivre)
    {
        AliasCategoria[] aliasesDestino = destino.Aliases.ToArray();
        CategoriasUsuario sut = new(idUsuario, [categoriaComAlias, destino]);

        IItemLoteCategorias[] lote =
        [
            new CategoriaNova(nomeCategoriaNova, alias: null),
            new AliasCategoriaExistente(destino, aliasLivre),
            new AliasCategoriaExistente(destino, categoriaComAlias.Aliases[0].Alias),
        ];

        Result<IReadOnlyList<CategoriaDespesa>, Erro> result = sut.Resolver(lote);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroAliasCategoriaJaAtribuido>()
            .Which.IdCategoria.Should().Be(categoriaComAlias.Id);
        destino.Aliases.Should().Equal(aliasesDestino);
        sut.Should().Equal(categoriaComAlias, destino);
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_CategoriaNovaComAliasDeExistente_Deve_RetornarFalhaSemIncluirANova(
        CategoriaDespesa existente,
        TextoObrigatorio nomeCategoriaNova)
    {
        CategoriasUsuario sut = existente.MontarCategoriasUsuario();

        Result<IReadOnlyList<CategoriaDespesa>, Erro> result = sut.Resolver([new CategoriaNova(nomeCategoriaNova, existente.Aliases[0].Alias)]);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroAliasCategoriaJaAtribuido>()
            .Which.IdCategoria.Should().Be(existente.Id);
        sut.Should().Equal(existente);
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_MesmoAliasParaDoisDestinosNoLote_Deve_RetornarFalha(
        IdUsuario idUsuario,
        TextoObrigatorio nome,
        TextoObrigatorio outroNome,
        Alias alias)
    {
        CategoriasUsuario sut = new(idUsuario, categorias: []);

        Result<IReadOnlyList<CategoriaDespesa>, Erro> result =
            sut.Resolver([new CategoriaNova(nome, alias), new CategoriaNova(outroNome, alias)]);

        result.Should().Fail().Which.Should().BeOfType<ErroAliasCategoriaJaAtribuido>();
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_ItemComCategoriaForaDaColecao_Deve_LancarExcecao(
        [Frozen] IdUsuario idUsuario,
        CategoriaDespesa categoriaForaColecao,
        Alias alias)
    {
        CategoriasUsuario sut = new(idUsuario, categorias: []);

        Action act = () => sut.Resolver([new AliasCategoriaExistente(categoriaForaColecao, alias)]);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("itens")
            .WithMessage("O agregado não está na coleção.*");
    }

    [Theory, DomainAutoData]
    public void Resolver_Quando_ItemDeTipoDesconhecido_Deve_LancarExcecao(IdUsuario idUsuario)
    {
        CategoriasUsuario sut = new(idUsuario, categorias: []);

        Action act = () => sut.Resolver([new ItemDesconhecido()]);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("itens")
            .WithMessage("Item de lote desconhecido: ItemDesconhecido.*");
    }

    [Theory, DomainAutoData]
    public void Renomear_Quando_NomeLivre_Deve_TrocarONomeSemMudarOsAliases(CategoriaDespesa categoria, TextoObrigatorio nome)
    {
        AliasCategoria[] antes = categoria.Aliases.ToArray();
        CategoriasUsuario sut = categoria.MontarCategoriasUsuario();

        UnitResult<Erro> result = sut.Renomear(categoria, nome);

        result.Should().Succeed();
        categoria.Nome.Should().Be(nome);
        categoria.Aliases.Should().Equal(antes);
    }

    [Theory, DomainAutoData]
    public void Renomear_Quando_DuasComOMesmoNomeENomeLivre_Deve_TrocarONomeSoDaCategoria(
        [Frozen] IdUsuario idUsuario,
        [Frozen] TextoObrigatorio nomeRepetido,
        CategoriaDespesa categoria,
        CategoriaDespesa categoriaMesmoNome)
    {
        TextoObrigatorio nomeLivre = (TextoObrigatorio)$"{nomeRepetido} 2";
        CategoriasUsuario sut = new(idUsuario, [categoria, categoriaMesmoNome]);

        UnitResult<Erro> result = sut.Renomear(categoria, nomeLivre);

        result.Should().Succeed();
        categoria.Nome.Should().Be(nomeLivre);
        categoriaMesmoNome.Nome.Should().Be(nomeRepetido);
    }

    [Theory, DomainAutoData]
    public void Renomear_Quando_ProprioNomeComOutraCaixa_Deve_TrocarONome(CategoriaDespesa categoria)
    {
        TextoObrigatorio outraCaixa = (TextoObrigatorio)categoria.Nome.Value.ToUpperInvariant();
        CategoriasUsuario sut = categoria.MontarCategoriasUsuario();

        UnitResult<Erro> result = sut.Renomear(categoria, outraCaixa);

        result.Should().Succeed();
        categoria.Nome.Should().Be(outraCaixa);
    }

    [Theory, DomainAutoData]
    public void Renomear_Quando_NomeDeOutraCategoria_Deve_RetornarFalhaSemRenomear(
        [Frozen] IdUsuario idUsuario,
        CategoriaDespesa outraCategoria,
        CategoriaDespesa categoria)
    {
        TextoObrigatorio nomeAntes = categoria.Nome;
        CategoriasUsuario sut = new(idUsuario, [outraCategoria, categoria]);

        UnitResult<Erro> result = sut.Renomear(categoria, outraCategoria.Nome);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroCategoriaJaCadastrada>()
            .Which.IdCategoria.Should().Be(outraCategoria.Id);
        categoria.Nome.Should().Be(nomeAntes);
    }

    [Theory, DomainAutoData]
    public void Renomear_Quando_CategoriaOutros_Deve_RetornarFalhaSemRenomear(IdUsuario idUsuario, TextoObrigatorio nome)
    {
        CategoriaDespesa outros = CategoriaDespesa.CriarOutros(idUsuario);
        CategoriasUsuario sut = outros.MontarCategoriasUsuario();

        UnitResult<Erro> result = sut.Renomear(outros, nome);

        result.Should().Fail().Which.Should().Be(ErroCategoriaOutrosNaoRenomeavel.Instancia);
        outros.Nome.Should().Be(CategoriaDespesa.NomeOutros);
    }

    [Theory, DomainAutoData]
    public void Renomear_Quando_CategoriaForaDaColecao_Deve_LancarExcecao(
        [Frozen] IdUsuario idUsuario,
        CategoriaDespesa categoriaForaColecao,
        TextoObrigatorio nome)
    {
        CategoriasUsuario sut = new(idUsuario, categorias: []);

        Action act = () => sut.Renomear(categoriaForaColecao, nome);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("categoria")
            .WithMessage("O agregado não está na coleção.*");
    }

    [Theory, DomainAutoData]
    public void ObterDoAlias_Quando_CategoriaTemOAlias_Deve_DevolverACategoria(
        [Frozen] IdUsuario idUsuario,
        CategoriaDespesa categoria,
        Fixture fixture)
    {
        fixture.Inject((Alias)"Supermercado São João");
        CategoriaDespesa categoriaComAlias = fixture.Create<CategoriaDespesa>();
        CategoriasUsuario sut = new(idUsuario, [categoria, categoriaComAlias]);

        Maybe<CategoriaDespesa> result = sut.ObterDoAlias((Alias)"SUPERMERCADO  sao joao");

        result.Should().HaveValue(categoriaComAlias);
    }

    [Theory, DomainAutoData]
    public void ObterDoAlias_Quando_NenhumaCategoriaTemOAlias_Deve_DevolverVazio(CategoriaDespesa categoria, Alias aliasSemCategoria)
    {
        CategoriasUsuario sut = categoria.MontarCategoriasUsuario();

        Maybe<CategoriaDespesa> result = sut.ObterDoAlias(aliasSemCategoria);

        result.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void ObterDoAlias_Quando_AliasNulo_Deve_DevolverVazio(CategoriaDespesa categoria)
    {
        CategoriasUsuario sut = categoria.MontarCategoriasUsuario();

        Maybe<CategoriaDespesa> result = sut.ObterDoAlias(alias: null);

        result.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void ListarAliasesPendentes_Quando_SemCategorias_Deve_DevolverTodosOsTextos(
        IdUsuario idUsuario,
        LancamentoConta primeiro,
        LancamentoConta segundo)
    {
        CategoriasUsuario sut = new(idUsuario, categorias: []);

        IReadOnlyList<Alias> result = sut.ListarAliasesPendentes([primeiro, segundo]);

        result.Select(a => a.TextoOriginal).Should().Equal(primeiro.CategoriaBanco, segundo.CategoriaBanco);
    }

    [Theory, DomainAutoData]
    public void ListarAliasesPendentes_Quando_AliasEmOutraCaixaComAcentoOuEspacosRepetidos_Deve_OmitirOTexto(
        LancamentoConta lancamento,
        Fixture fixture)
    {
        fixture.Inject((Alias)"Supermercado São João");
        CategoriaDespesa categoria = fixture.Create<CategoriaDespesa>();
        CategoriasUsuario sut = categoria.MontarCategoriasUsuario();

        IReadOnlyList<Alias> result = sut.ListarAliasesPendentes([ComCategoria(lancamento, "SUPERMERCADO  sao joao")]);

        result.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void ListarAliasesPendentes_Quando_GrafiasDiferentesDoMesmoTexto_Deve_DevolverUmComOOriginalDaPrimeira(
        IdUsuario idUsuario,
        LancamentoConta lancamento)
    {
        LancamentoConta[] lancamentos = [ComCategoria(lancamento, "Restaurante São João"), ComCategoria(lancamento, "RESTAURANTE  SAO JOAO")];
        CategoriasUsuario sut = new(idUsuario, categorias: []);

        IReadOnlyList<Alias> result = sut.ListarAliasesPendentes(lancamentos);

        result.Should().ContainSingle().Which.TextoOriginal.Should().Be("Restaurante São João");
    }

    [Theory, DomainAutoData]
    public void ListarAliasesPendentes_Quando_VariosTextos_Deve_ManterAOrdemDaPrimeiraOcorrencia(
        IdUsuario idUsuario,
        LancamentoConta lancamento,
        string primeira,
        string segunda,
        string terceira)
    {
        LancamentoConta[] lancamentos =
        [
            ComCategoria(lancamento, primeira),
            ComCategoria(lancamento, segunda),
            ComCategoria(lancamento, primeira),
            ComCategoria(lancamento, terceira),
        ];
        CategoriasUsuario sut = new(idUsuario, categorias: []);

        IReadOnlyList<Alias> result = sut.ListarAliasesPendentes(lancamentos);

        result.Select(a => a.TextoOriginal).Should().Equal(primeira, segunda, terceira);
    }

    [Theory, DomainAutoData]
    public void ListarAliasesPendentes_Quando_CategoriaBancoNula_Deve_Ignorar(IdUsuario idUsuario, LancamentoConta lancamento)
    {
        CategoriasUsuario sut = new(idUsuario, categorias: []);

        IReadOnlyList<Alias> result = sut.ListarAliasesPendentes([ComCategoria(lancamento, categoriaBanco: null)]);

        result.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void ListarAliasesPendentes_Quando_TextoNaoViraAlias_Deve_Ignorar(IdUsuario idUsuario, LancamentoConta lancamento)
    {
        CategoriasUsuario sut = new(idUsuario, categorias: []);

        IReadOnlyList<Alias> result = sut.ListarAliasesPendentes([ComCategoria(lancamento, "́́")]);

        result.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void ListarAliasesPendentes_Quando_LancamentoDeEntrada_Deve_DevolverACategoria(
        IdUsuario idUsuario,
        LancamentoConta lancamento,
        ReaisNaoNegativo valorEntrada)
    {
        LancamentoConta estorno = ComValor(lancamento, valorEntrada);
        CategoriasUsuario sut = new(idUsuario, categorias: []);

        IReadOnlyList<Alias> result = sut.ListarAliasesPendentes([estorno]);

        result.Should().ContainSingle().Which.TextoOriginal.Should().Be(lancamento.CategoriaBanco);
    }

    [Theory, DomainAutoData]
    public void ConferirCategoriasBanco_Quando_TodosOsTextosSaoAlias_Deve_RetornarSucesso(
        [Frozen] Alias alias,
        CategoriaDespesa categoria,
        LancamentoConta lancamento)
    {
        CategoriasUsuario sut = categoria.MontarCategoriasUsuario();

        UnitResult<Erro> result = sut.ConferirCategoriasBanco([ComCategoria(lancamento, alias.TextoOriginal), ComCategoria(lancamento, categoriaBanco: null)]);

        result.Should().Succeed();
    }

    [Theory, DomainAutoData]
    public void ConferirCategoriasBanco_Quando_TextoSemAlias_Deve_RetornarCategoriasBancoNaoResolvidas(
        [Frozen] Alias alias,
        CategoriaDespesa categoria,
        LancamentoConta lancamento,
        string semAlias)
    {
        CategoriasUsuario sut = categoria.MontarCategoriasUsuario();

        UnitResult<Erro> result = sut.ConferirCategoriasBanco([ComCategoria(lancamento, alias.TextoOriginal), ComCategoria(lancamento, semAlias)]);

        result.Should().Fail().Which.Should().Be(ErroCategoriasBancoNaoResolvidas.Instancia);
    }

    private static LancamentoConta ComCategoria(LancamentoConta lancamento, string? categoriaBanco)
    {
        return LancamentoConta.Criar(
            lancamento.Data,
            lancamento.Hora,
            lancamento.Valor,
            lancamento.Descricao,
            lancamento.Contraparte,
            categoriaBanco,
            lancamento.OperacaoInvestimento,
            lancamento.Identidade);
    }

    private static LancamentoConta ComValor(LancamentoConta lancamento, Reais valor)
    {
        return LancamentoConta.Criar(
            lancamento.Data,
            lancamento.Hora,
            valor,
            lancamento.Descricao,
            lancamento.Contraparte,
            lancamento.CategoriaBanco,
            lancamento.OperacaoInvestimento,
            lancamento.Identidade);
    }

    private sealed record ItemDesconhecido : IItemLoteCategorias;
}
