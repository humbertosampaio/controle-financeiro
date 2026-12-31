using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

namespace ControleFinanceiro.Domain.Tests.Transacoes;

public sealed class ContraparteTests
{
    [Theory, DomainAutoData]
    public void DoTexto_Deve_GuardarApenasOTexto(TextoObrigatorio texto)
    {
        Contraparte result = Contraparte.DoTexto(texto);

        result.Texto.Should().Be(texto);
        result.Titularidade.Should().Be(Titularidade.NaoInformada);
        result.Ispb.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void DeMesmaTitularidade_Deve_GuardarOTextoEOBanco(TextoObrigatorio texto, Ispb ispb)
    {
        Contraparte result = Contraparte.DeMesmaTitularidade(texto, ispb);

        result.Texto.Should().Be(texto);
        result.Titularidade.Should().Be(Titularidade.Mesma);
        result.Ispb.Should().Be(ispb);
    }

    [Theory, DomainAutoData]
    public void DeOutraTitularidade_Deve_NaoTerBanco(TextoObrigatorio texto)
    {
        Contraparte result = Contraparte.DeOutraTitularidade(texto);

        result.Texto.Should().Be(texto);
        result.Titularidade.Should().Be(Titularidade.Outra);
        result.Ispb.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void IdentificarPelosDocumentos_Quando_DocumentosIguais_Deve_SerDeMesmaTitularidade(TextoObrigatorio texto, Cpf cpf, Ispb ispb)
    {
        Contraparte result = Contraparte.IdentificarPelosDocumentos(texto, cpf, (Documento)cpf.Value, ispb);

        result.Should().Be(Contraparte.DeMesmaTitularidade(texto, ispb));
    }

    [Theory, DomainAutoData]
    public void IdentificarPelosDocumentos_Quando_DocumentosDiferentes_Deve_SerDeOutraTitularidadeSemOBanco(
        TextoObrigatorio texto,
        Cpf cpfTitular,
        Cnpj cnpjTerceiro,
        Ispb ispb)
    {
        Contraparte result = Contraparte.IdentificarPelosDocumentos(texto, cpfTitular, cnpjTerceiro, ispb);

        result.Should().Be(Contraparte.DeOutraTitularidade(texto));
    }

    [Theory, DomainAutoData]
    public void IdentificarPelosDocumentos_Quando_SemDocumentoTitular_Deve_DeixarATitularidadeNaoInformada(TextoObrigatorio texto, Cpf cpfContraparte, Ispb ispb)
    {
        Contraparte result = Contraparte.IdentificarPelosDocumentos(texto, documentoTitular: null, cpfContraparte, ispb);

        result.Should().Be(Contraparte.DoTexto(texto));
    }

    [Theory, DomainAutoData]
    public void IdentificarPelosDocumentos_Quando_SemDocumentoContraparte_Deve_DeixarATitularidadeNaoInformada(TextoObrigatorio texto, Cpf cpfTitular, Ispb ispb)
    {
        Contraparte result = Contraparte.IdentificarPelosDocumentos(texto, cpfTitular, documentoContraparte: null, ispb);

        result.Should().Be(Contraparte.DoTexto(texto));
    }

    [Theory, DomainAutoData]
    public void IdentificarPelosDocumentos_Quando_SemOsDoisDocumentos_Deve_DeixarATitularidadeNaoInformada(TextoObrigatorio texto, Ispb ispb)
    {
        Contraparte result = Contraparte.IdentificarPelosDocumentos(texto, documentoTitular: null, documentoContraparte: null, ispb);

        result.Should().Be(Contraparte.DoTexto(texto));
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_MesmosDados_Deve_SerIgual(TextoObrigatorio texto, Ispb ispb)
    {
        Contraparte.DeMesmaTitularidade(texto, ispb).Should().Be(Contraparte.DeMesmaTitularidade(texto, ispb));
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_BancosDiferentes_Deve_SerDiferente(TextoObrigatorio texto, Ispb ispb, Ispb outroIspb)
    {
        Contraparte.DeMesmaTitularidade(texto, ispb).Should().NotBe(Contraparte.DeMesmaTitularidade(texto, outroIspb));
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_TitularidadesDiferentes_Deve_SerDiferente(TextoObrigatorio texto)
    {
        Contraparte.DoTexto(texto).Should().NotBe(Contraparte.DeOutraTitularidade(texto));
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_TextosDiferentes_Deve_SerDiferente(TextoObrigatorio texto, TextoObrigatorio outroTexto)
    {
        Contraparte.DoTexto(texto).Should().NotBe(Contraparte.DoTexto(outroTexto));
    }
}
