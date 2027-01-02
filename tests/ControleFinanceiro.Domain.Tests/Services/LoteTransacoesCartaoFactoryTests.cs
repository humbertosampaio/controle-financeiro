using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Categorias;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class LoteTransacoesCartaoFactoryTests
{
    [Theory, DomainAutoData]
    public void Criar_Quando_LancamentoComParcela_Deve_CriarTransacaoParcelada(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        [Frozen] Parcela parcela,
        LancamentoCartao lancamento)
    {
        Result<IReadOnlyList<TransacaoCartao>, Erro> result = CriarComCategoriasResolvidas(idUsuario, cartao, importacao, [lancamento]);

        TransacaoCartao transacao = result.Should().Succeed().Which.Should().ContainSingle().Subject;
        transacao.Parcela.Should().Be(parcela);
        transacao.EhParcelada.Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_CartaoDoUsuario_Deve_CopiarOMesDaFaturaDaImportacao(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        LancamentoCartao primeiro,
        LancamentoCartao segundo)
    {
        Result<IReadOnlyList<TransacaoCartao>, Erro> result = CriarComCategoriasResolvidas(idUsuario, cartao, importacao, [primeiro, segundo]);

        result.Should().Succeed().Which.Should().OnlyContain(t => t.MesVencimentoFatura == importacao.MesVencimento);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_CartaoDoUsuario_Deve_UsarOBancoDoCartaoNaChave(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        LancamentoCartao lancamento)
    {
        Result<IReadOnlyList<TransacaoCartao>, Erro> result = CriarComCategoriasResolvidas(idUsuario, cartao, importacao, [lancamento]);

        TransacaoCartao transacao = result.Should().Succeed().Which.Should().ContainSingle().Subject;
        transacao.IdCartao.Should().Be(cartao.Id);
        transacao.Chave.Should().Be(ChaveDeduplicacao.Calcular(cartao.Banco, cartao.Id, lancamento.Identidade, ordinal: 1));
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_IdentidadesCompostasPeloMesmoIdentificador_Deve_GerarUmaTransacaoParaCadaPeloOrdinal(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        string identificador,
        DateOnly data,
        Reais valor,
        TextoObrigatorio descricao)
    {
        IdentidadeLancamento identidade = IdentidadeLancamento.Composta(identificador).Value.ComValor(valor);
        LancamentoCartao lancamento = LancamentoCartao.Criar(data, hora: null, valor, descricao, textoContraparte: null, parcela: null, categoriaBanco: null, identidade);
        Result<IReadOnlyList<TransacaoCartao>, Erro> result = CriarComCategoriasResolvidas(idUsuario, cartao, importacao, [lancamento, lancamento]);

        result.Should().Succeed().Which.Select(t => t.Chave).Should().Equal(
            ChaveDeduplicacao.Calcular(cartao.Banco, cartao.Id, identidade, ordinal: 1),
            ChaveDeduplicacao.Calcular(cartao.Banco, cartao.Id, identidade, ordinal: 2));
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_CartaoNaoPertenceAoUsuario_Deve_RetornarFalha(
        IdUsuario idUsuario,
        [Frozen] Cartao cartaoDeOutroUsuario,
        ImportacaoFatura importacao,
        LancamentoCartao lancamento)
    {
        Result<IReadOnlyList<TransacaoCartao>, Erro> result = CriarComCategoriasResolvidas(idUsuario, cartaoDeOutroUsuario, importacao, [lancamento]);

        result.Should().FailWith(ErroOrigemNaoPertenceAoUsuario.Instancia);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_ImportacaoDeOutroCartao_Deve_LancarExcecao(
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        ImportacaoFatura importacaoDeOutroCartao,
        LancamentoCartao lancamento)
    {
        Action criar = () => CriarComCategoriasResolvidas(idUsuario, cartao, importacaoDeOutroCartao, [lancamento]);

        criar.Should().ThrowExactly<ArgumentException>().WithParameterName("importacao");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_CategoriaBancoSemAlias_Deve_RetornarCategoriasBancoNaoResolvidas(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        LancamentoCartao lancamento)
    {
        Result<IReadOnlyList<TransacaoCartao>, Erro> result = LoteTransacoesCartaoFactory.Criar(
            idUsuario,
            new CategoriasUsuario(idUsuario, categorias: []),
            cartao,
            importacao,
            [lancamento]);

        result.Should().FailWith(ErroCategoriasBancoNaoResolvidas.Instancia);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_CategoriasDeOutroUsuario_Deve_LancarExcecao(
        CategoriaDespesa categoriaOutroUsuario,
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        LancamentoCartao lancamento)
    {
        Action criar = () => LoteTransacoesCartaoFactory.Criar(
            cartao.IdUsuario,
            categoriaOutroUsuario.MontarCategoriasUsuario(),
            cartao,
            importacao,
            [lancamento]);

        criar.Should().ThrowExactly<ArgumentException>().WithParameterName("categoriasUsuario");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SaidaNoCartao_Deve_TerADescricaoComoTextoBeneficiario(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        IdentidadeLancamento identidade,
        DateOnly data,
        ReaisNaoNegativo valor,
        TextoObrigatorio estabelecimento)
    {
        LancamentoCartao compra = LancamentoCartao.Criar(data, hora: null, -valor, estabelecimento, textoContraparte: null, parcela: null, categoriaBanco: null, identidade);

        Result<IReadOnlyList<TransacaoCartao>, Erro> result = CriarComCategoriasResolvidas(idUsuario, cartao, importacao, [compra]);

        result.Should().Succeed()
            .Which.Should().ContainSingle()
            .Which.TextoBeneficiario.Should().Be(estabelecimento);
    }

    /// <remarks>O estorno e o pagamento da fatura entram no cartão com valor positivo.</remarks>
    [Theory, DomainAutoData]
    public void Criar_Quando_EntradaNoCartaoComoEstornoOuPagamentoFatura_Deve_FicarSemTextoBeneficiario(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        IdentidadeLancamento identidade,
        DateOnly data,
        ReaisNaoNegativo valor,
        TextoObrigatorio descricao)
    {
        LancamentoCartao entrada = LancamentoCartao.Criar(data, hora: null, valor, descricao, textoContraparte: null, parcela: null, categoriaBanco: null, identidade);

        Result<IReadOnlyList<TransacaoCartao>, Erro> result = CriarComCategoriasResolvidas(idUsuario, cartao, importacao, [entrada]);

        result.Should().Succeed()
            .Which.Should().ContainSingle()
            .Which.TextoBeneficiario.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_DescricaoDaCompraSemAlias_Deve_CriarATransacaoComOAliasDaDescricao(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        IdentidadeLancamento identidade,
        DateOnly data,
        ReaisNaoNegativo valor,
        TextoObrigatorio estabelecimento)
    {
        LancamentoCartao compra = LancamentoCartao.Criar(data, hora: null, -valor, estabelecimento, textoContraparte: null, parcela: null, categoriaBanco: null, identidade);

        Result<IReadOnlyList<TransacaoCartao>, Erro> result = LoteTransacoesCartaoFactory.Criar(
            idUsuario,
            new CategoriasUsuario(idUsuario, categorias: []),
            cartao,
            importacao,
            [compra]);

        result.Should().Succeed().Which.Should().ContainSingle().Which.AliasTextoBeneficiario.Should().Be((Alias)(string)estabelecimento);
    }

    /// <summary>Cria o lote com uma categoria para cada categoria do banco dos lançamentos, para não falhar por isso.</summary>
    private static Result<IReadOnlyList<TransacaoCartao>, Erro> CriarComCategoriasResolvidas(
        IdUsuario idUsuario,
        Cartao cartao,
        ImportacaoFatura importacao,
        IReadOnlyList<LancamentoCartao> lancamentos)
    {
        CategoriasUsuario categorias = CategoriasResolvidas.Dos(idUsuario, lancamentos);
        return LoteTransacoesCartaoFactory.Criar(idUsuario, categorias, cartao, importacao, lancamentos);
    }
}
