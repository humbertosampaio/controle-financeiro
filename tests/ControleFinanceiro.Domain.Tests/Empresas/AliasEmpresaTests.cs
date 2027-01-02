using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Documentos;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Empresas;

public sealed class AliasEmpresaTests
{
    [Fact]
    public void Criar_Quando_TextoValido_Deve_GuardarOOriginalAparadoEONormalizado()
    {
        Result<AliasEmpresa> result = AliasEmpresa.Criar(" A.B.C.  Serviços ");

        AliasEmpresa alias = result.Should().Succeed().Subject;
        alias.TextoOriginal.Should().Be("A.B.C.  Serviços");
        alias.TextoNormalizado.Should().Be("A.B.C. SERVICOS");
        alias.ToString().Should().Be("A.B.C.  Serviços");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("---")]
    public void Criar_Quando_SemLetraNemDigito_Deve_RetornarFalha(string? texto)
    {
        Result<AliasEmpresa> result = AliasEmpresa.Criar(texto);

        result.Should().FailWith("O alias da empresa precisa ter ao menos uma letra ou um dígito.");
    }

    [Theory]
    [InlineDomainAutoData(FormaDocumento.CpfComPontuacao, "ABC Serviços ")]
    [InlineDomainAutoData(FormaDocumento.CpfMascaradoBanco, "ABC Serviços ")]
    [InlineDomainAutoData(FormaDocumento.CnpjPuro, "ABC Serviços ")]
    [InlineDomainAutoData(FormaDocumento.CnpjComLetras, "ABC Serviços ")]
    [InlineDomainAutoData(FormaDocumento.CnpjPuro, "ABC")]
    [InlineDomainAutoData(FormaDocumento.CnpjPuro, "")]
    public void Criar_Quando_TemDocumento_Deve_RetornarFalhaSemOTexto(FormaDocumento forma, string prefixo, DocumentosDeTeste documentos)
    {
        Result<AliasEmpresa> result = AliasEmpresa.Criar($"{prefixo}{documentos.Em(forma)}");

        result.Should().FailWith("O alias da empresa não pode ter CPF nem CNPJ.");
    }

    [Fact]
    public void OperadorExplicito_Quando_TextoInvalido_Deve_LancarExcecao()
    {
        Func<AliasEmpresa> act = () => (AliasEmpresa)"---";

        act.Should().ThrowExactly<ResultFailureException>();
    }

    [Theory]
    [InlineData("ABC")]
    [InlineData("A B C")]
    [InlineData("a-b-c")]
    public void Igualdade_Quando_SoMudamOsSeparadores_Deve_SerIgual(string outro)
    {
        AliasEmpresa sut = (AliasEmpresa)"A.B.C.";

        sut.Should().Be((AliasEmpresa)outro);
    }

    [Fact]
    public void Igualdade_Quando_OutroTexto_Deve_SerDiferente()
    {
        AliasEmpresa sut = (AliasEmpresa)"ABC";

        sut.Should().NotBe((AliasEmpresa)"ABCD");
    }

    [Fact]
    public void ObterMencionadoEm_Quando_TextoTrazMaisDeUm_Deve_SerODeMaisLetrasEDigitos()
    {
        // O primeiro é o maior quando se contam os separadores.
        AliasEmpresa[] aliases = [(AliasEmpresa)"A. - B. - C.", (AliasEmpresa)"ABC Tec"];

        Maybe<AliasEmpresa> result = AliasEmpresa.ObterMencionadoEm((TextoNormalizado)"PIX ABC TEC", aliases);

        result.Should().HaveValue(aliases[1]);
    }

    [Fact]
    public void ObterMencionadoEm_Quando_Empate_Deve_SerOPrimeiro()
    {
        AliasEmpresa[] aliases = [(AliasEmpresa)"XYZ", (AliasEmpresa)"ABC"];

        Maybe<AliasEmpresa> result = AliasEmpresa.ObterMencionadoEm((TextoNormalizado)"PIX ABC XYZ", aliases);

        result.Should().HaveValue(aliases[0]);
    }

    [Fact]
    public void ObterMencionadoEm_Quando_TextoNaoTrazNenhum_Deve_FicarVazio()
    {
        AliasEmpresa[] aliases = [(AliasEmpresa)"ABC", (AliasEmpresa)"XYZ"];

        Maybe<AliasEmpresa> result = AliasEmpresa.ObterMencionadoEm((TextoNormalizado)"PIX ABCD", aliases);

        result.Should().HaveNoValue();
    }
}
