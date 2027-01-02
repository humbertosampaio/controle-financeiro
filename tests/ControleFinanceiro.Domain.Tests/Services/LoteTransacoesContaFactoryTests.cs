using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Categorias;
using ControleFinanceiro.Tests.Shared.Transacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class LoteTransacoesContaFactoryTests
{
    [Theory, DomainAutoData]
    public void Criar_Quando_ContaDoUsuario_Deve_CriarUmaTransacaoPorLancamentoNaOrdem(
        [Frozen] IdUsuario idUsuario,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao,
        LancamentoConta primeiro,
        LancamentoConta segundo)
    {
        Result<IReadOnlyList<TransacaoConta>, Erro> result = CriarComCategoriasResolvidas(idUsuario, conta, importacao, [primeiro, segundo]);

        IReadOnlyList<TransacaoConta> transacoes = result.Should().Succeed().Subject;
        transacoes.Select(t => t.Descricao).Should().Equal(primeiro.Descricao, segundo.Descricao);
        transacoes.Should().AllSatisfy(t => t.IdConta.Should().Be(conta.Id));
        transacoes.Select(t => t.Chave).Should().Equal(
            ChaveDeduplicacao.CalcularLote(conta.Banco, conta.Id, [primeiro.Identidade, segundo.Identidade]));
    }

    [Theory, DomainAutoData]
    public void Criar_Deve_CopiarOsCamposDoLancamentoParaATransacao(
        [Frozen] IdUsuario idUsuario,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao,
        LancamentoConta lancamento)
    {
        Result<IReadOnlyList<TransacaoConta>, Erro> result = CriarComCategoriasResolvidas(idUsuario, conta, importacao, [lancamento]);

        TransacaoConta transacao = result.Should().Succeed().Which.Should().ContainSingle().Subject;
        transacao.Data.Should().Be(lancamento.Data);
        transacao.Hora.Should().Be(lancamento.Hora);
        transacao.Valor.Should().Be(lancamento.Valor);
        transacao.Descricao.Should().Be(lancamento.Descricao);
        transacao.Contraparte.Should().Be(lancamento.Contraparte);
        transacao.CategoriaBanco.Should().Be(lancamento.CategoriaBanco);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_TitularidadeInformada_Deve_CopiarAContraparteParaATransacao(
        [Frozen] IdUsuario idUsuario,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao,
        LancamentoConta lancamento,
        Contraparte contraparte)
    {
        LancamentoConta lancamentoComTitularidade = lancamento.ComContraparte(contraparte);

        Result<IReadOnlyList<TransacaoConta>, Erro> result = CriarComCategoriasResolvidas(idUsuario, conta, importacao, [lancamentoComTitularidade]);

        result.Should().Succeed()
            .Which.Should().ContainSingle()
            .Which.Contraparte.Should().Be(contraparte);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_OperacaoInvestimentoInformada_Deve_CopiarAOperacaoSemMudarAChave(
        [Frozen] IdUsuario idUsuario,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao,
        LancamentoConta lancamentoSemOperacao)
    {
        LancamentoConta rendimento = lancamentoSemOperacao.ComoEntradaInvestimento(OperacaoInvestimento.Rendimento);

        Result<IReadOnlyList<TransacaoConta>, Erro> result = CriarComCategoriasResolvidas(idUsuario, conta, importacao, [rendimento]);

        TransacaoConta transacao = result.Should().Succeed().Which.Should().ContainSingle().Subject;
        transacao.OperacaoInvestimento.Should().Be(OperacaoInvestimento.Rendimento);
        transacao.Chave.Should().Be(ChaveDeduplicacao.Calcular(conta.Banco, conta.Id, lancamentoSemOperacao.Identidade, ordinal: 1));
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_TitularidadeInformada_Deve_ManterAChave(
        [Frozen] IdUsuario idUsuario,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao,
        LancamentoConta lancamentoSemTitularidade,
        Contraparte contraparte)
    {
        LancamentoConta lancamentoComTitularidade = lancamentoSemTitularidade.ComContraparte(contraparte);

        Result<IReadOnlyList<TransacaoConta>, Erro> result = CriarComCategoriasResolvidas(idUsuario, conta, importacao, [lancamentoComTitularidade]);

        result.Should().Succeed()
            .Which.Should().ContainSingle()
            .Which.Chave.Should().Be(ChaveDeduplicacao.Calcular(conta.Banco, conta.Id, lancamentoSemTitularidade.Identidade, ordinal: 1));
    }

    [Theory, DomainAutoData]
    public void Criar_Deve_LigarCadaTransacaoAoUsuarioEAImportacao(
        [Frozen] IdUsuario idUsuario,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao,
        LancamentoConta primeiro,
        LancamentoConta segundo)
    {
        Result<IReadOnlyList<TransacaoConta>, Erro> result = CriarComCategoriasResolvidas(idUsuario, conta, importacao, [primeiro, segundo]);

        result.Should().Succeed().Which.Should().AllSatisfy(t =>
        {
            t.IdUsuario.Should().Be(idUsuario);
            t.IdImportacao.Should().Be(importacao.Id);
        });
    }

    [Theory, DomainAutoData]
    public void Criar_Deve_GerarIdVersao7ParaCadaTransacao(
        [Frozen] IdUsuario idUsuario,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao,
        LancamentoConta lancamento)
    {
        Result<IReadOnlyList<TransacaoConta>, Erro> result = CriarComCategoriasResolvidas(idUsuario, conta, importacao, [lancamento]);

        result.Should().Succeed()
            .Which.Should().ContainSingle()
            .Which.Id.Value.Version.Should().Be(7);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_LancamentosIdenticosSemIdExterno_Deve_GerarUmaTransacaoParaCada(
        [Frozen] IdUsuario idUsuario,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao,
        LancamentoConta lancamento)
    {
        Result<IReadOnlyList<TransacaoConta>, Erro> result = CriarComCategoriasResolvidas(idUsuario, conta, importacao, [lancamento, lancamento]);

        result.Should().Succeed()
            .Which.Select(t => t.Chave).Should().HaveCount(2).And.OnlyHaveUniqueItems();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_ContaNaoPertenceAoUsuario_Deve_RetornarFalha(
        IdUsuario idUsuario,
        [Frozen] ContaBancaria contaDeOutroUsuario,
        ImportacaoExtrato importacao,
        LancamentoConta lancamento)
    {
        Result<IReadOnlyList<TransacaoConta>, Erro> result = CriarComCategoriasResolvidas(idUsuario, contaDeOutroUsuario, importacao, [lancamento]);

        result.Should().FailWith(ErroOrigemNaoPertenceAoUsuario.Instancia);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_ImportacaoDeOutraConta_Deve_LancarExcecao(
        [Frozen] IdUsuario idUsuario,
        ContaBancaria conta,
        ImportacaoExtrato importacaoDeOutraConta,
        LancamentoConta lancamento)
    {
        Action criar = () => CriarComCategoriasResolvidas(idUsuario, conta, importacaoDeOutraConta, [lancamento]);

        criar.Should().ThrowExactly<ArgumentException>().WithParameterName("importacao");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SaidaNaContaComContraparte_Deve_TerAContraparteComoTextoBeneficiario(
        [Frozen] IdUsuario idUsuario,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao,
        IdentidadeLancamento identidade,
        DateOnly data,
        ReaisNaoNegativo valor,
        TextoObrigatorio descricao,
        TextoObrigatorio textoContraparte)
    {
        LancamentoConta saida = LancamentoConta.Criar(data, hora: null, -valor, descricao, Contraparte.DoTexto(textoContraparte), categoriaBanco: null, OperacaoInvestimento.NaoInformada, identidade);

        Result<IReadOnlyList<TransacaoConta>, Erro> result = CriarComCategoriasResolvidas(idUsuario, conta, importacao, [saida]);

        result.Should().Succeed()
            .Which.Should().ContainSingle()
            .Which.TextoBeneficiario.Should().Be(textoContraparte);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SaidaNaContaSemContraparte_Deve_FicarSemTextoBeneficiario(
        [Frozen] IdUsuario idUsuario,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao,
        IdentidadeLancamento identidade,
        DateOnly data,
        ReaisNaoNegativo valor,
        TextoObrigatorio descricao)
    {
        LancamentoConta boleto = LancamentoConta.Criar(data, hora: null, -valor, descricao, Contraparte.DoTexto(texto: null), categoriaBanco: null, OperacaoInvestimento.NaoInformada, identidade);

        Result<IReadOnlyList<TransacaoConta>, Erro> result = CriarComCategoriasResolvidas(idUsuario, conta, importacao, [boleto]);

        result.Should().Succeed()
            .Which.Should().ContainSingle()
            .Which.TextoBeneficiario.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_EntradaNaConta_Deve_FicarSemTextoBeneficiario(
        [Frozen] IdUsuario idUsuario,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao,
        IdentidadeLancamento identidade,
        DateOnly data,
        ReaisNaoNegativo valor,
        TextoObrigatorio descricao,
        TextoObrigatorio textoContraparte)
    {
        LancamentoConta entrada = LancamentoConta.Criar(data, hora: null, valor, descricao, Contraparte.DoTexto(textoContraparte), categoriaBanco: null, OperacaoInvestimento.NaoInformada, identidade);

        Result<IReadOnlyList<TransacaoConta>, Erro> result = CriarComCategoriasResolvidas(idUsuario, conta, importacao, [entrada]);

        result.Should().Succeed()
            .Which.Should().ContainSingle()
            .Which.TextoBeneficiario.Should().BeNull();
    }

    [Theory]
    [InlineDomainAutoData(-0.01, true)]
    [InlineDomainAutoData(0, false)]
    [InlineDomainAutoData(0.01, false)]
    public void Criar_Deve_TerSaidaSoComValorNegativo(
        decimal valor,
        bool esperado,
        [Frozen] IdUsuario idUsuario,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao,
        IdentidadeLancamento identidade,
        DateOnly data,
        TextoObrigatorio descricao)
    {
        LancamentoConta lancamento = LancamentoConta.Criar(data, hora: null, valor, descricao, Contraparte.DoTexto(texto: null), categoriaBanco: null, OperacaoInvestimento.NaoInformada, identidade);

        Result<IReadOnlyList<TransacaoConta>, Erro> result = CriarComCategoriasResolvidas(idUsuario, conta, importacao, [lancamento]);

        result.Should().Succeed()
            .Which.Should().ContainSingle()
            .Which.EhSaida.Should().Be(esperado);
    }

    [Theory]
    [InlineDomainAutoData(-0.01, false)]
    [InlineDomainAutoData(0, false)]
    [InlineDomainAutoData(0.01, true)]
    public void Criar_Deve_TerEntradaSoComValorPositivo(
        decimal valor,
        bool esperado,
        [Frozen] IdUsuario idUsuario,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao,
        IdentidadeLancamento identidade,
        DateOnly data,
        TextoObrigatorio descricao)
    {
        LancamentoConta lancamento = LancamentoConta.Criar(data, hora: null, valor, descricao, Contraparte.DoTexto(texto: null), categoriaBanco: null, OperacaoInvestimento.NaoInformada, identidade);

        Result<IReadOnlyList<TransacaoConta>, Erro> result = CriarComCategoriasResolvidas(idUsuario, conta, importacao, [lancamento]);

        result.Should().Succeed()
            .Which.Should().ContainSingle()
            .Which.EhEntrada.Should().Be(esperado);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_ValorZeroNaConta_Deve_FicarSemTextoBeneficiario(
        [Frozen] IdUsuario idUsuario,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao,
        IdentidadeLancamento identidade,
        DateOnly data,
        TextoObrigatorio descricao,
        TextoObrigatorio textoContraparte)
    {
        LancamentoConta ajuste = LancamentoConta.Criar(data, hora: null, valor: 0m, descricao, Contraparte.DoTexto(textoContraparte), categoriaBanco: null, OperacaoInvestimento.NaoInformada, identidade);

        Result<IReadOnlyList<TransacaoConta>, Erro> result = CriarComCategoriasResolvidas(idUsuario, conta, importacao, [ajuste]);

        result.Should().Succeed()
            .Which.Should().ContainSingle()
            .Which.TextoBeneficiario.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_TextoBeneficiarioSemAlias_Deve_CriarATransacaoComOAliasDoTexto(
        [Frozen] IdUsuario idUsuario,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao,
        IdentidadeLancamento identidade,
        DateOnly data,
        ReaisNaoNegativo valor,
        TextoObrigatorio descricao,
        TextoObrigatorio semAlias)
    {
        LancamentoConta saida = LancamentoConta.Criar(data, hora: null, -valor, descricao, Contraparte.DoTexto(semAlias), categoriaBanco: null, OperacaoInvestimento.NaoInformada, identidade);

        Result<IReadOnlyList<TransacaoConta>, Erro> result = LoteTransacoesContaFactory.Criar(
            idUsuario,
            new CategoriasUsuario(idUsuario, categorias: []),
            conta,
            importacao,
            [saida]);

        result.Should().Succeed().Which.Should().ContainSingle().Which.AliasTextoBeneficiario.Should().Be((Alias)semAlias.Value);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_CategoriaBancoSemAlias_Deve_RetornarCategoriasBancoNaoResolvidas(
        [Frozen] IdUsuario idUsuario,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao,
        LancamentoConta lancamento)
    {
        Result<IReadOnlyList<TransacaoConta>, Erro> result = LoteTransacoesContaFactory.Criar(
            idUsuario,
            new CategoriasUsuario(idUsuario, categorias: []),
            conta,
            importacao,
            [lancamento]);

        result.Should().FailWith(ErroCategoriasBancoNaoResolvidas.Instancia);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_BeneficiarioECategoriaPendentes_Deve_RetornarCategoriasBancoNaoResolvidas(
        [Frozen] IdUsuario idUsuario,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao,
        IdentidadeLancamento identidade,
        DateOnly data,
        ReaisNaoNegativo valor,
        TextoObrigatorio descricao,
        TextoObrigatorio semAlias,
        string categoriaBanco)
    {
        LancamentoConta saida = LancamentoConta.Criar(data, hora: null, -valor, descricao, Contraparte.DoTexto(semAlias), categoriaBanco, OperacaoInvestimento.NaoInformada, identidade);

        Result<IReadOnlyList<TransacaoConta>, Erro> result = LoteTransacoesContaFactory.Criar(
            idUsuario,
            new CategoriasUsuario(idUsuario, categorias: []),
            conta,
            importacao,
            [saida]);

        result.Should().FailWith(ErroCategoriasBancoNaoResolvidas.Instancia);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_CategoriasDeOutroUsuario_Deve_LancarExcecao(
        CategoriaDespesa categoriaDeOutroUsuario,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao,
        LancamentoConta lancamento)
    {
        Action criar = () => LoteTransacoesContaFactory.Criar(
            conta.IdUsuario,
            categoriaDeOutroUsuario.MontarCategoriasUsuario(),
            conta,
            importacao,
            [lancamento]);

        criar.Should().ThrowExactly<ArgumentException>().WithParameterName("categoriasUsuario");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_LoteVazio_Deve_RetornarListaVazia(
        [Frozen] IdUsuario idUsuario,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao)
    {
        Result<IReadOnlyList<TransacaoConta>, Erro> result = CriarComCategoriasResolvidas(idUsuario, conta, importacao, lancamentos: []);

        result.Should().Succeed()
            .Which.Should().BeEmpty();
    }

    /// <summary>Cria o lote com uma categoria para cada categoria do banco dos lançamentos, para não falhar por isso.</summary>
    private static Result<IReadOnlyList<TransacaoConta>, Erro> CriarComCategoriasResolvidas(
        IdUsuario idUsuario,
        ContaBancaria conta,
        ImportacaoExtrato importacao,
        IReadOnlyList<LancamentoConta> lancamentos)
    {
        CategoriasUsuario categorias = CategoriasResolvidas.Dos(idUsuario, lancamentos);
        return LoteTransacoesContaFactory.Criar(idUsuario, categorias, conta, importacao, lancamentos);
    }
}
