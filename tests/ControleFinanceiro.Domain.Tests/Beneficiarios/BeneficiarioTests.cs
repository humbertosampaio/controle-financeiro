using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Documentos;

namespace ControleFinanceiro.Domain.Tests.Beneficiarios;

public sealed class BeneficiarioTests
{
    [Theory, DomainAutoData]
    public void PossuiAlias_Quando_MesmoTextoNormalizado_Deve_RetornarVerdadeiro([Frozen] Alias alias, Beneficiario beneficiario)
    {
        string desnormalizado = $"  {alias.TextoOriginal.ToLowerInvariant()} ";

        bool result = beneficiario.PossuiAlias((Alias)desnormalizado);

        result.Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void PossuiAlias_Quando_AliasDeOutroTexto_Deve_RetornarFalso(Beneficiario beneficiario, Alias outroAlias)
    {
        bool result = beneficiario.PossuiAlias(outroAlias);

        result.Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void PossuiAlias_Quando_AliasNulo_Deve_RetornarFalso(Beneficiario beneficiario)
    {
        bool result = beneficiario.PossuiAlias(alias: null);

        result.Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void RemoverAlias_Quando_PossuiOAlias_Deve_Remover([Frozen] Alias alias, Beneficiario beneficiario)
    {
        beneficiario.RemoverAlias(alias);

        beneficiario.Aliases.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void RemoverAlias_Quando_NaoPossuiOAlias_Deve_ManterOsAliases(Beneficiario beneficiario, Alias outroAlias)
    {
        IReadOnlyList<AliasBeneficiario> antes = beneficiario.Aliases.ToArray();

        beneficiario.RemoverAlias(outroAlias);

        beneficiario.Aliases.Should().Equal(antes);
    }

    [Theory, DomainAutoData]
    public void Renomear_Deve_TrocarONomeSemMudarOsAliases(Beneficiario beneficiario, TextoObrigatorio nome)
    {
        IReadOnlyList<AliasBeneficiario> antes = beneficiario.Aliases.ToArray();

        beneficiario.Renomear(nome);

        beneficiario.Nome.Should().Be(nome);
        beneficiario.Aliases.Should().Equal(antes);
    }

    [Theory, DomainAutoData]
    public void DesassociarCategoria_Quando_Definida_Deve_Desassociar(
        [Frozen] IdUsuario idUsuario,
        Beneficiario beneficiario,
        CategoriaDespesa categoria)
    {
        beneficiario.IdUsuario.Should().Be(idUsuario);
        AlteracaoCategoriaBeneficiarioService.Alterar(beneficiario, categoria);

        beneficiario.DesassociarCategoria();

        beneficiario.IdCategoria.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void DesassociarCategoria_Quando_NaoDefinida_Deve_ContinuarSemCategoria(Beneficiario beneficiario)
    {
        beneficiario.DesassociarCategoria();

        beneficiario.IdCategoria.Should().BeNull();
    }

    [Theory, TextoSemDocumentoAutoData]
    public void NomesSemDocumentos_Deve_TrazerONomeEOsAliasesNaFormaDeComparar([Frozen] Alias alias, Beneficiario beneficiario)
    {
        IReadOnlyList<TextoNormalizado> result = beneficiario.NomesSemDocumentos();

        result.Should().Equal((TextoNormalizado)beneficiario.Nome, (TextoNormalizado)alias.TextoOriginal);
    }

    [Theory, TextoSemDocumentoAutoData]
    public void NomesSemDocumentos_Quando_NomeComDocumento_Deve_TirarODocumento(
        Beneficiario beneficiario,
        TextoObrigatorio nome,
        DocumentosDeTeste documentos)
    {
        beneficiario.Renomear((TextoObrigatorio)$"{nome} {documentos.Em(FormaDocumento.CnpjComPontuacao)}");

        IReadOnlyList<TextoNormalizado> result = beneficiario.NomesSemDocumentos();

        result[0].Should().Be((TextoNormalizado)nome);
    }

    [Theory, TextoSemDocumentoAutoData]
    public void NomesSemDocumentos_Quando_AliasApenasDocumento_Deve_DeixarOAliasDeFora(DocumentosDeTeste documentos, Fixture fixture)
    {
        fixture.Inject((Alias)documentos.Em(FormaDocumento.CpfMascaradoBanco));
        Beneficiario beneficiario = fixture.Create<Beneficiario>();

        IReadOnlyList<TextoNormalizado> result = beneficiario.NomesSemDocumentos();

        result.Should().Equal((TextoNormalizado)beneficiario.Nome);
    }
}
