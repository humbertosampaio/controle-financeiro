using Microsoft.CodeAnalysis;

namespace ControleFinanceiro.Analyzers.Tests;

public sealed class PrimitiveIdAnalyzerTests
{
    private readonly PrimitiveIdAnalyzer _analisador = new();

    [Theory]
    [InlineData(PropriedadeGuid)]
    [InlineData(CampoGuid)]
    [InlineData(ParametroLong)]
    [InlineData(ColecaoGuid)]
    [InlineData(ArrayGuidPrefixoPlural)]
    [InlineData(RetornoResultString)]
    public async Task Analisar_Quando_NomeIdComPrimitivo_Deve_Apontar(string codigo)
    {
        Diagnostic[] apontados = await Analise.ApontarAsync(_analisador, codigo);

        apontados.Should().ContainSingle().Which.Id.Should().Be("CF0015");
    }

    [Theory]
    [InlineData(IdVogen)]
    [InlineData(NomeIdentificador)]
    [InlineData(MembroPrivado)]
    [InlineData(MembroTipoInterno)]
    public async Task Analisar_Quando_IdTipadoOuNomeSemId_Deve_NaoApontar(string codigo)
    {
        Diagnostic[] apontados = await Analise.ApontarAsync(_analisador, codigo);

        apontados.Should().BeEmpty();
    }

    /// <summary>A factory do value object recebe o primitivo, como o <c>IdentidadeLancamento.Composta</c>.</summary>
    [Fact]
    public async Task Analisar_Quando_FactoryValueObject_Deve_NaoApontar()
    {
        Diagnostic[] apontados = await Analise.ApontarAsync(_analisador, FactoryValueObject);

        apontados.Should().BeEmpty();
    }

    /// <summary>Quem aponta é a declaração da base: o <c>override</c> só repete o tipo dela.</summary>
    [Fact]
    public async Task Analisar_Quando_Override_Deve_ApontarApenasBase()
    {
        Diagnostic[] apontados = await Analise.ApontarAsync(_analisador, Override);

        apontados.Should().ContainSingle()
            .Which.Location.GetLineSpan().StartLinePosition.Line.Should().Be(LinhaIdBase);
    }

    /// <summary>Vem desligada porque vale só no Domain: o <c>.editorconfig</c> a liga lá.</summary>
    [Fact]
    public void Regra_Deve_VirDesligadaPorPadrao()
    {
        PrimitiveIdAnalyzer.Regra.IsEnabledByDefault.Should().BeFalse();
    }

    private const string PropriedadeGuid = """
        using System;

        public class Cartao
        {
            public Guid IdUsuario { get; }
        }
        """;

    private const string CampoGuid = """
        using System;

        public class Cartao
        {
            public readonly Guid IdUsuario;
        }
        """;

    private const string ParametroLong = """
        public class Cartao
        {
            public void Vincular(long cartaoId)
            {
            }
        }
        """;

    private const string ColecaoGuid = """
        using System;
        using System.Collections.Generic;

        public class Lote
        {
            public IEnumerable<Guid> Ids { get; } = [];
        }
        """;

    private const string ArrayGuidPrefixoPlural = """
        using System;

        public class Lote
        {
            public Lote(Guid[] idsCartoes)
            {
            }
        }
        """;

    private const string RetornoResultString = """
        using CSharpFunctionalExtensions;

        public class Lancamento
        {
            public Result<string?> IdExterno() => "1";
        }
        """;

    private const string IdVogen = """
        public readonly struct IdUsuario;

        public class Cartao
        {
            public IdUsuario IdUsuario { get; }
        }
        """;

    private const string NomeIdentificador = """
        public class Lancamento
        {
            public string Identificador { get; } = "1";
        }
        """;

    private const string MembroPrivado = """
        using System;

        public class Cartao
        {
            private readonly Guid _idUsuario;

            internal Guid IdUsuario => _idUsuario;
        }
        """;

    private const string MembroTipoInterno = """
        using System;

        internal class Cartao
        {
            public Guid IdUsuario { get; }
        }
        """;

    private const int LinhaIdBase = 4;

    private const string Override = """
        using System;

        public abstract class Base
        {
            public abstract Guid Id { get; }
        }

        public sealed class Derivada : Base
        {
            public override Guid Id { get; } = Guid.Empty;
        }
        """;

    private const string FactoryValueObject = """
        using CSharpFunctionalExtensions;
        using System.Collections.Generic;

        public sealed class Identidade : ValueObject
        {
            private Identidade()
            {
            }

            public static Result<Identidade> Composta(string? identificador) => new Identidade();

            protected override IEnumerable<object?> GetEqualityComponents()
            {
                yield break;
            }
        }
        """;
}
