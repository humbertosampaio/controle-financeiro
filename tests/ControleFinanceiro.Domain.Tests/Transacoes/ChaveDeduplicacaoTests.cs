using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Transacoes;

public sealed class ChaveDeduplicacaoTests
{
    private static readonly DateOnly _dia = new(2026, 03, 05);

    public static readonly TheoryData<string?> ChavesInvalidas = new(
        null,
        "",
        new string('a', count: 63),
        new string('a', count: 65),
        new string('A', count: 64),
        new string('g', count: 64));

    [Fact]
    public void Calcular_Quando_IdentidadeComposta_Deve_RetornarHashDoTextoCanonico()
    {
        // v1|336|conta|0192a5b0-0000-7000-8000-000000000001|2026-03-05|14:30:00|-123.40|PADARIA SÃO JOÃO||1
        IdConta idConta = IdConta.From(Guid.Parse("0192a5b0-0000-7000-8000-000000000001"));
        IdentidadeLancamento identidade = IdentidadeLancamento.Composta(_dia)
            .ComHora(new TimeOnly(14, 30))
            .ComValor(-123.4m)
            .ComTexto("  padaria   são  joão ")
            .ComTexto(null);

        ChaveDeduplicacao result = ChaveDeduplicacao.Calcular(Banco.C6, idConta, identidade, ordinal: 1);

        result.Value.Should().Be("8291c95715ac914ebfe285b05fd092a1964f389c6ba3106b11b0485352e8d5d0");
    }

    [Fact]
    public void Calcular_Quando_IdentidadeCompostaPeloIdentificador_Deve_RetornarHashDoTextoCanonico()
    {
        // v1|323|cartao|0192a5b0-0000-7000-8000-000000000002|aB-123|1
        IdCartao idCartao = IdCartao.From(Guid.Parse("0192a5b0-0000-7000-8000-000000000002"));

        ChaveDeduplicacao result = ChaveDeduplicacao.Calcular(Banco.MercadoPago, idCartao, IdentidadeLancamento.Composta(" aB-123 ").Value, ordinal: 1);

        result.Value.Should().Be("0914a0ffdce00d7c4976292d05a99fb60a981855172335c3e9c948819942cc55");
    }

    [Theory, DomainAutoData]
    public void Calcular_Quando_SeparadorDentroDeUmCampo_Deve_RetornarChavesDiferentes(
        Banco banco,
        IdConta idConta,
        DateOnly data)
    {
        IdentidadeLancamento separadorNoPrimeiro = IdentidadeLancamento.Composta(data).ComTexto("A|B").ComTexto("C");
        IdentidadeLancamento separadorNoSegundo = IdentidadeLancamento.Composta(data).ComTexto("A").ComTexto("B|C");

        ChaveDeduplicacao result = ChaveDeduplicacao.Calcular(banco, idConta, separadorNoPrimeiro, ordinal: 1);

        result.Should().NotBe(ChaveDeduplicacao.Calcular(banco, idConta, separadorNoSegundo, ordinal: 1));
    }

    [Theory, DomainAutoData]
    public void Calcular_Quando_ContaECartaoComOMesmoId_Deve_RetornarChavesDiferentes(
        Banco banco,
        Guid id,
        IdentidadeLancamento identidade)
    {
        ChaveDeduplicacao result = ChaveDeduplicacao.Calcular(banco, IdConta.From(id), identidade, ordinal: 1);

        result.Should().NotBe(ChaveDeduplicacao.Calcular(banco, IdCartao.From(id), identidade, ordinal: 1));
    }

    [Theory, DomainAutoData]
    public void Calcular_Quando_BancoDiferente_Deve_RetornarChavesDiferentes(IdConta idConta, IdentidadeLancamento identidade)
    {
        ChaveDeduplicacao result = ChaveDeduplicacao.Calcular(Banco.C6, idConta, identidade, ordinal: 1);

        result.Should().NotBe(ChaveDeduplicacao.Calcular(Banco.MercadoPago, idConta, identidade, ordinal: 1));
    }

    [Theory, DomainAutoData]
    public void Calcular_Quando_OrdinalDiferente_Deve_RetornarChavesDiferentes(
        Banco banco,
        IdConta idConta,
        IdentidadeLancamento identidade)
    {
        ChaveDeduplicacao result = ChaveDeduplicacao.Calcular(banco, idConta, identidade, ordinal: 1);

        result.Should().NotBe(ChaveDeduplicacao.Calcular(banco, idConta, identidade, ordinal: 2));
    }

    [Theory, DomainAutoData]
    public void Calcular_Quando_OrdinalMenorQueUm_Deve_LancarExcecao(
        Banco banco,
        IdConta idConta,
        IdentidadeLancamento identidade)
    {
        Func<ChaveDeduplicacao> act = () => ChaveDeduplicacao.Calcular(banco, idConta, identidade, ordinal: 0);

        act.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    [Theory, DomainAutoData]
    public void CalcularLote_Quando_IdentidadesIguais_Deve_NumerarDeUmAN(
        Banco banco,
        IdConta idConta,
        IdentidadeLancamento identidade,
        IdentidadeLancamento outra)
    {
        IReadOnlyList<ChaveDeduplicacao> result = ChaveDeduplicacao.CalcularLote(banco, idConta, [identidade, outra, identidade]);

        result.Should().Equal(
            ChaveDeduplicacao.Calcular(banco, idConta, identidade, ordinal: 1),
            ChaveDeduplicacao.Calcular(banco, idConta, outra, ordinal: 1),
            ChaveDeduplicacao.Calcular(banco, idConta, identidade, ordinal: 2));
    }

    [Theory, DomainAutoData]
    public void CalcularLote_Quando_LoteReimportado_Deve_RetornarAsMesmasChaves(
        Banco banco,
        IdConta idConta,
        IdentidadeLancamento identidade,
        IdentidadeLancamento outra)
    {
        IdentidadeLancamento[] lote = [identidade, identidade, outra];

        IReadOnlyList<ChaveDeduplicacao> result = ChaveDeduplicacao.CalcularLote(banco, idConta, lote);

        result.Should().Equal(ChaveDeduplicacao.CalcularLote(banco, idConta, lote));
    }

    [Theory, DomainAutoData]
    public void CalcularLote_Quando_PeriodoParcialmenteSobreposto_Deve_RepetirAsChavesDoDiaEmComum(
        Banco banco,
        IdConta idConta)
    {
        IdentidadeLancamento diaAnterior = Identidade(_dia.AddDays(-1), "Padaria");
        IdentidadeLancamento compraNoDiaEmComum = Identidade(_dia, "Padaria");
        IdentidadeLancamento outraCompraNoDiaEmComum = Identidade(_dia, "Mercado");
        IdentidadeLancamento diaSeguinte = Identidade(_dia.AddDays(1), "Padaria");

        IReadOnlyList<ChaveDeduplicacao> primeiroLote = ChaveDeduplicacao.CalcularLote(
            banco, idConta, [diaAnterior, compraNoDiaEmComum, compraNoDiaEmComum, outraCompraNoDiaEmComum]);
        IReadOnlyList<ChaveDeduplicacao> result = ChaveDeduplicacao.CalcularLote(
            banco, idConta, [compraNoDiaEmComum, compraNoDiaEmComum, outraCompraNoDiaEmComum, diaSeguinte]);

        result.Intersect(primeiroLote).Should().Equal(primeiroLote.Skip(1));
    }

    [Fact]
    public void Criar_Quando_SessentaEQuatroHexMinusculos_Deve_RetornarSucesso()
    {
        string chave = "8291c95715ac914ebfe285b05fd092a1964f389c6ba3106b11b0485352e8d5d0";

        Result<ChaveDeduplicacao> result = ChaveDeduplicacao.Criar(chave);

        result.Should().Succeed().Which.Value.Should().Be(chave);
    }

    [Theory]
    [MemberData(nameof(ChavesInvalidas))]
    public void Criar_Quando_NaoSaoSessentaEQuatroHexMinusculos_Deve_RetornarFalha(string? chave)
    {
        Result<ChaveDeduplicacao> result = ChaveDeduplicacao.Criar(chave);

        result.Should().FailWith("A chave de deduplicação deve ter 64 caracteres hexadecimais minúsculos");
    }

    [Fact]
    public void OperadorExplicito_Quando_ValorValido_Deve_RetornarInstancia()
    {
        string chave = "8291c95715ac914ebfe285b05fd092a1964f389c6ba3106b11b0485352e8d5d0";

        ChaveDeduplicacao result = (ChaveDeduplicacao)chave;

        result.Value.Should().Be(chave);
    }

    [Theory]
    [MemberData(nameof(ChavesInvalidas))]
    public void OperadorExplicito_Quando_ValorInvalido_Deve_LancarExcecao(string? chave)
    {
        Func<ChaveDeduplicacao> act = () => (ChaveDeduplicacao)chave;

        act.Should().ThrowExactly<ResultFailureException>();
    }

    // A data e a descrição são o assunto do teste: a sobreposição depende delas.
    private static IdentidadeLancamento Identidade(DateOnly data, string descricao) =>
        IdentidadeLancamento.Composta(data).ComTexto(descricao);
}
