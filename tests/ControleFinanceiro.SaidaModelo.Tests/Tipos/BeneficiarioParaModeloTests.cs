using AutoFixture.Xunit2;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Beneficiarios;
using ControleFinanceiro.Tests.Shared.Documentos;
using ControleFinanceiro.Tests.Shared.Respostas;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

public sealed class BeneficiarioParaModeloTests
{
    [Theory, DomainAutoData]
    public void Serializar_Deve_TerSomenteOsCamposPermitidos(
        [Frozen] IdUsuario idUsuario,
        Beneficiario beneficiario,
        CategoriaDespesa categoria)
    {
        beneficiario.IdUsuario.Should().Be(idUsuario);
        // A serialização omite nulos: sem a categoria definida, o teste não pegaria o vazamento dela.
        AlteracaoCategoriaBeneficiarioService.Alterar(beneficiario, categoria);

        JsonObject json = beneficiario.ParaModelo().Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("nome", "aliases");
    }

    [Theory, DomainAutoData]
    public void Serializar_Quando_NomeSoComDocumento_Deve_SairODocumentoMascarado(DocumentosDeTeste documentos, Beneficiario beneficiario)
    {
        beneficiario.Renomear((TextoObrigatorio)documentos.Em(FormaDocumento.CpfPuro));

        JsonObject json = beneficiario.ParaModelo().Serializar();

        new BeneficiarioLido(json).Nome.Should().Be(documentos.Mascarado(FormaDocumento.CpfPuro));
    }

    [Theory]
    [InlineDomainAutoData(FormaDocumento.CpfComPontuacao)]
    [InlineDomainAutoData(FormaDocumento.CnpjPuro)]
    public void Serializar_Quando_NomeBeneficiarioComDocumento_Deve_SairSemODocumento(FormaDocumento forma, DocumentosDeTeste documentos, Beneficiario beneficiario)
    {
        beneficiario.Renomear((TextoObrigatorio)$"FULANO {documentos.Em(forma)}");

        JsonObject json = beneficiario.ParaModelo().Serializar();

        new BeneficiarioLido(json).Nome.Should().Be($"FULANO {documentos.Mascarado(forma)}");
    }

    [Theory]
    [InlineDomainAutoData(FormaDocumento.CpfComPontuacao)]
    [InlineDomainAutoData(FormaDocumento.CnpjComLetras)]
    public void Serializar_Quando_AliasComDocumento_Deve_SairSemODocumento(FormaDocumento forma, DocumentosDeTeste documentos, Fixture fixture)
    {
        fixture.Inject((Alias)$"FULANO {documentos.Em(forma)}");

        JsonObject json = fixture.Create<Beneficiario>().ParaModelo().Serializar();

        Aliases(json).Should().Equal($"FULANO {documentos.Mascarado(forma)}");
    }

    [Theory, DomainAutoData]
    public void Serializar_Quando_AliasSoComDocumento_Deve_SairODocumentoMascarado(DocumentosDeTeste documentos, Fixture fixture)
    {
        fixture.Inject((Alias)documentos.Em(FormaDocumento.CpfPuro));

        JsonObject json = fixture.Create<Beneficiario>().ParaModelo().Serializar();

        Aliases(json).Should().Equal(documentos.Mascarado(FormaDocumento.CpfPuro));
    }

    [Theory, DomainAutoData]
    public void Serializar_Quando_AliasesIguaisDepoisDaMascara_Deve_SairUmSo(DocumentosDeTeste documentos, Fixture fixture)
    {
        fixture.Inject((Alias)$"FULANO {documentos.Em(FormaDocumento.CpfComPontuacao)}");
        Beneficiario beneficiario = fixture.Create<Beneficiario>();
        Alias mascaradoBanco = (Alias)$"FULANO {documentos.Em(FormaDocumento.CpfMascaradoBanco)}";
        beneficiario.MontarBeneficiariosUsuario().Resolver([new AliasBeneficiarioExistente(beneficiario, mascaradoBanco)]).Should().Succeed();

        JsonObject json = beneficiario.ParaModelo().Serializar();

        Aliases(json).Should().Equal($"FULANO {documentos.Mascarado(FormaDocumento.CpfComPontuacao)}");
    }

    [Theory, DomainAutoData]
    public void Serializar_Quando_AliasesComCpfsDiferentes_Deve_SairOsDois(Generator<Cpf> cpfs, Fixture fixture)
    {
        Cpf primeiro = cpfs.First();
        string visiveisPrimeiro = primeiro.Value[3..8];
        Cpf segundo = cpfs.First(cpf => cpf.Value[3..8] != visiveisPrimeiro);
        fixture.Inject((Alias)$"FULANO {primeiro}");
        Beneficiario beneficiario = fixture.Create<Beneficiario>();
        Alias outro = (Alias)$"FULANO {segundo}";
        beneficiario.MontarBeneficiariosUsuario().Resolver([new AliasBeneficiarioExistente(beneficiario, outro)]).Should().Succeed();

        JsonObject json = beneficiario.ParaModelo().Serializar();

        Aliases(json).Should().HaveCount(2).And.OnlyHaveUniqueItems();
    }

    private static IReadOnlyList<string> Aliases(JsonObject json) => new BeneficiarioLido(json).Aliases;
}
