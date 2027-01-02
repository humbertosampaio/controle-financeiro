using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Documentos;

namespace ControleFinanceiro.Domain.Tests.Shared.ValueObjects;

public sealed class DocumentoMascaradoTests
{
    [Theory]
    [InlineDomainAutoData(FormaDocumento.CpfPuro)]
    [InlineDomainAutoData(FormaDocumento.CpfComPontuacao)]
    [InlineDomainAutoData(FormaDocumento.CpfComEspacos)]
    [InlineDomainAutoData(FormaDocumento.CnpjPuro)]
    [InlineDomainAutoData(FormaDocumento.CnpjComPontuacao)]
    [InlineDomainAutoData(FormaDocumento.CnpjComEspacos)]
    [InlineDomainAutoData(FormaDocumento.CnpjComLetras)]
    [InlineDomainAutoData(FormaDocumento.CnpjComLetrasComPontuacao)]
    public void Criar_Quando_DocumentoValido_Deve_MascararParcialmente(FormaDocumento forma, DocumentosDeTeste documentos)
    {
        DocumentoMascarado result = DocumentoMascarado.Criar($"LOJA FICTICIA {documentos.Em(forma)}");

        result.Value.Should().Be($"LOJA FICTICIA {documentos.Mascarado(forma)}");
    }

    [Theory]
    [InlineDomainAutoData(FormaDocumento.CpfPuro)]
    [InlineDomainAutoData(FormaDocumento.CnpjPuro)]
    public void Criar_Quando_DocumentoNumericoColadoALetras_Deve_MascararParcialmente(FormaDocumento forma, DocumentosDeTeste documentos)
    {
        DocumentoMascarado result = DocumentoMascarado.Criar($"LOJA FICTICIA{documentos.Em(forma)}");

        result.Value.Should().Be($"LOJA FICTICIA{documentos.Mascarado(forma)}");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_CnpjComLetrasMinusculas_Deve_MascararComARaizEmMaiusculas(DocumentosDeTeste documentos)
    {
        string cnpjMinusculo = documentos.Em(FormaDocumento.CnpjComLetras).ToLowerInvariant();

        DocumentoMascarado result = DocumentoMascarado.Criar($"LOJA FICTICIA {cnpjMinusculo}");

        result.Value.Should().Be($"LOJA FICTICIA {documentos.Mascarado(FormaDocumento.CnpjComLetras)}");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_DoisDocumentos_Deve_MascararOsDois(DocumentosDeTeste documentos)
    {
        DocumentoMascarado result = DocumentoMascarado.Criar(
            $"{documentos.Em(FormaDocumento.CpfPuro)} LOJA FICTICIA {documentos.Em(FormaDocumento.CnpjComLetras)}");

        result.Value.Should().Be(
            $"{documentos.Mascarado(FormaDocumento.CpfPuro)} LOJA FICTICIA {documentos.Mascarado(FormaDocumento.CnpjComLetras)}");
    }

    [Fact]
    public void Criar_Quando_CpfMascaradoBanco_Deve_NormalizarParaAMascaraParcial()
    {
        DocumentoMascarado result = DocumentoMascarado.Criar("FULANO FICTICIO ***.456.789-**");

        result.Value.Should().Be("FULANO FICTICIO ***.456.78*-**");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_CpfCompletoEMascaradoBanco_Deve_SairIguais(DocumentosDeTeste documentos)
    {
        DocumentoMascarado completo = DocumentoMascarado.Criar(documentos.Em(FormaDocumento.CpfComPontuacao));

        DocumentoMascarado result = DocumentoMascarado.Criar(documentos.Em(FormaDocumento.CpfMascaradoBanco));

        result.Should().Be(completo);
    }

    /// <summary>Formatos de CPF mascarado sem exemplo nos bancos: ficam crus, como diz o sumário da classe.</summary>
    [Theory]
    [InlineData("FULANO FICTICIO ***456789**")]
    [InlineData("FULANO FICTICIO XXX.456.789-XX")]
    [InlineData("FULANO FICTICIO •••.456.789-••")]
    [InlineData("FULANO FICTICIO ****.456.789-**")]
    public void Criar_Quando_CpfMascaradoDeOutraForma_Deve_ManterOTexto(string texto)
    {
        DocumentoMascarado result = DocumentoMascarado.Criar(texto);

        result.Value.Should().Be(texto);
    }

    [Theory]
    [InlineDomainAutoData(FormaDocumento.CpfPuro)]
    [InlineDomainAutoData(FormaDocumento.CpfMascaradoBanco)]
    [InlineDomainAutoData(FormaDocumento.CnpjPuro)]
    [InlineDomainAutoData(FormaDocumento.CnpjComLetras)]
    public void Criar_Deve_SerIdempotente(FormaDocumento forma, DocumentosDeTeste documentos)
    {
        DocumentoMascarado mascarado = DocumentoMascarado.Criar($"LOJA FICTICIA {documentos.Em(forma)}");

        DocumentoMascarado result = DocumentoMascarado.Criar(mascarado);

        result.Should().Be(mascarado);
    }

    /// <summary>
    /// Documenta o risco aceito, listado no sumário da classe. Nenhum destes textos traz um documento válido, então os
    /// valores são o assunto do teste.
    /// </summary>
    [Theory]
    [InlineData("FULANO FICTICIO 12345678900")]
    [InlineData("LOJA FICTICIA 11222333000182")]
    [InlineData("LOJA FICTICIA 12.ABC.345/01DE-99")]
    [InlineData("PEDIDO 1234567890912")]
    [InlineData("CONTA 987654")]
    [InlineData("TELEFONE 11 91234-5678")]
    [InlineData("PIX fulano.ficticio@exemplo.com.br")]
    [InlineData("VENCIMENTO 05/03/2026")]
    [InlineData("AGENCIA 1234")]
    [InlineData("PARCELA 01/12")]
    [InlineData("MERCADOLIVRE22")]
    public void Criar_Quando_NaoEDocumentoValido_Deve_ManterOTexto(string texto)
    {
        DocumentoMascarado result = DocumentoMascarado.Criar(texto);

        result.Value.Should().Be(texto);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_DocumentoComSeparadorForaDaRegra_Deve_ManterOTexto(Cpf cpf)
    {
        string texto = $"FULANO FICTICIO {string.Join('_', cpf.Value.Chunk(3).Select(grupo => new string(grupo)))}";

        DocumentoMascarado result = DocumentoMascarado.Criar(texto);

        result.Value.Should().Be(texto);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_CnpjComLetrasColadoALetras_Deve_ManterOTexto(Cnpj cnpj)
    {
        string texto = $"LOJA{cnpj}";

        DocumentoMascarado result = DocumentoMascarado.Criar(texto);

        result.Value.Should().Be(texto);
    }

    [Theory]
    [InlineData(" LOJA FICTICIA ", "LOJA FICTICIA")]
    [InlineData("", "")]
    public void Criar_Deve_ApararOTexto(string texto, string esperado)
    {
        DocumentoMascarado result = DocumentoMascarado.Criar(texto);

        result.Value.Should().Be(esperado);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_DocumentoEntreEspacos_Deve_ApararOTexto(DocumentosDeTeste documentos)
    {
        DocumentoMascarado result = DocumentoMascarado.Criar($" {documentos.Em(FormaDocumento.CpfPuro)} ");

        result.Value.Should().Be(documentos.Mascarado(FormaDocumento.CpfPuro));
    }

    [Fact]
    public void Criar_Quando_Nulo_Deve_RetornarTextoVazio()
    {
        DocumentoMascarado result = DocumentoMascarado.Criar(texto: null);

        result.Value.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void OperadorExplicito_Deve_MascararComoOCriar(DocumentosDeTeste documentos)
    {
        DocumentoMascarado result = (DocumentoMascarado)$"LOJA FICTICIA {documentos.Em(FormaDocumento.CnpjComLetras)}";

        result.Value.Should().Be($"LOJA FICTICIA {documentos.Mascarado(FormaDocumento.CnpjComLetras)}");
    }

    [Theory, DomainAutoData]
    public void OperadorExplicito_Quando_TextoObrigatorio_Deve_MascararComoOCriar(DocumentosDeTeste documentos)
    {
        TextoObrigatorio texto = (TextoObrigatorio)$"LOJA FICTICIA {documentos.Em(FormaDocumento.CnpjComLetras)}";

        DocumentoMascarado result = (DocumentoMascarado)texto;

        result.Value.Should().Be($"LOJA FICTICIA {documentos.Mascarado(FormaDocumento.CnpjComLetras)}");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" - ")]
    public void TemConteudo_Quando_SoSeparadores_Deve_SerFalso(string texto)
    {
        DocumentoMascarado result = DocumentoMascarado.Criar(texto);

        result.TemConteudo.Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void TemConteudo_Quando_SoDocumentos_Deve_SerVerdadeiro(DocumentosDeTeste documentos)
    {
        DocumentoMascarado result = DocumentoMascarado.Criar(
            $"{documentos.Em(FormaDocumento.CpfPuro)} - {documentos.Em(FormaDocumento.CnpjComLetras)}");

        result.TemConteudo.Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void TemConteudo_Quando_SobraTexto_Deve_SerVerdadeiro(Cpf cpf)
    {
        DocumentoMascarado result = DocumentoMascarado.Criar($"CPF: {cpf}");

        result.TemConteudo.Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void ConteudoOuVazio_Quando_SoDocumento_Deve_ManterODocumentoMascarado(DocumentosDeTeste documentos)
    {
        DocumentoMascarado result = DocumentoMascarado.Criar(documentos.Em(FormaDocumento.CpfPuro));

        result.ConteudoOuVazio.Should().Be(documentos.Mascarado(FormaDocumento.CpfPuro));
    }

    [Theory, DomainAutoData]
    public void ConteudoOuVazio_Quando_SobraTexto_Deve_ManterODocumentoMascarado(DocumentosDeTeste documentos)
    {
        DocumentoMascarado result = DocumentoMascarado.Criar($"LOJA FICTICIA {documentos.Em(FormaDocumento.CpfPuro)}");

        result.ConteudoOuVazio.Should().Be($"LOJA FICTICIA {documentos.Mascarado(FormaDocumento.CpfPuro)}");
    }

    [Theory]
    [InlineDomainAutoData(FormaDocumento.CpfPuro)]
    [InlineDomainAutoData(FormaDocumento.CpfMascaradoBanco)]
    [InlineDomainAutoData(FormaDocumento.CnpjPuro)]
    [InlineDomainAutoData(FormaDocumento.CnpjComLetras)]
    public void TemDocumento_Quando_DocumentoNoTexto_Deve_SerVerdadeiro(FormaDocumento forma, DocumentosDeTeste documentos)
    {
        DocumentoMascarado sut = DocumentoMascarado.Criar($"PIX ENVIADO {documentos.Em(forma)} LOJA FICTICIA");

        sut.TemDocumento.Should().BeTrue();
    }

    [Theory]
    [InlineData("PIX ENVIADO LOJA FICTICIA")]
    [InlineData("PEDIDO 12345678901")]
    [InlineData("FULANO ***.456.7**-**")]
    public void TemDocumento_Quando_SemDocumentoMascarado_Deve_SerFalso(string texto)
    {
        DocumentoMascarado sut = DocumentoMascarado.Criar(texto);

        sut.TemDocumento.Should().BeFalse();
    }

    [Theory]
    [InlineDomainAutoData(FormaDocumento.CpfPuro)]
    [InlineDomainAutoData(FormaDocumento.CpfMascaradoBanco)]
    [InlineDomainAutoData(FormaDocumento.CnpjPuro)]
    [InlineDomainAutoData(FormaDocumento.CnpjComLetras)]
    public void SemDocumentos_Quando_DocumentoNoMeio_Deve_TirarApenasODocumento(FormaDocumento forma, DocumentosDeTeste documentos)
    {
        DocumentoMascarado sut = DocumentoMascarado.Criar($"PIX ENVIADO {documentos.Em(forma)} LOJA FICTICIA");

        DocumentoMascarado result = sut.SemDocumentos;

        result.TemDocumento.Should().BeFalse();
        result.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Should().Equal("PIX", "ENVIADO", "LOJA", "FICTICIA");
    }

    [Theory, DomainAutoData]
    public void SemDocumentos_Quando_ApenasDocumentos_Deve_FicarSemConteudo(DocumentosDeTeste documentos)
    {
        DocumentoMascarado sut = DocumentoMascarado.Criar(
            $"{documentos.Em(FormaDocumento.CpfComPontuacao)} {documentos.Em(FormaDocumento.CnpjComPontuacao)}");

        sut.SemDocumentos.TemConteudo.Should().BeFalse();
    }

    [Fact]
    public void SemDocumentos_Quando_SemDocumento_Deve_ManterOTexto()
    {
        DocumentoMascarado sut = DocumentoMascarado.Criar("PIX ENVIADO LOJA FICTICIA");

        sut.SemDocumentos.Should().Be(sut);
    }

    [Theory]
    [InlineDomainAutoData(FormaDocumento.CnpjPuro)]
    [InlineDomainAutoData(FormaDocumento.CnpjComPontuacao)]
    [InlineDomainAutoData(FormaDocumento.CnpjComEspacos)]
    public void MencionaCnpj_Quando_CnpjNumericoNoTexto_Deve_SerVerdadeiro(
        FormaDocumento forma,
        [Frozen] CnpjNumerico cnpjNumerico,
        DocumentosDeTeste documentos)
    {
        DocumentoMascarado sut = (DocumentoMascarado)$"PIX {documentos.Em(forma)} LOJA FICTICIA";

        sut.MencionaCnpj(cnpjNumerico.Cnpj).Should().BeTrue();
    }

    [Theory]
    [InlineDomainAutoData(FormaDocumento.CnpjComLetras)]
    [InlineDomainAutoData(FormaDocumento.CnpjComLetrasComPontuacao)]
    public void MencionaCnpj_Quando_CnpjComLetrasNoTexto_Deve_SerVerdadeiro(
        FormaDocumento forma,
        [Frozen] Cnpj cnpj,
        DocumentosDeTeste documentos)
    {
        DocumentoMascarado sut = (DocumentoMascarado)$"PIX {documentos.Em(forma)} LOJA FICTICIA";

        sut.MencionaCnpj(cnpj).Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void MencionaCnpj_Quando_FilialNoTexto_Deve_SerVerdadeiro(Cnpj cnpj)
    {
        DocumentoMascarado sut = (DocumentoMascarado)$"PIX {cnpj.MontarFilial()}";

        sut.MencionaCnpj(cnpj).Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void MencionaCnpj_Quando_OutraEmpresaNoTexto_Deve_SerFalso(Cnpj cnpj, Cnpj cnpjOutraEmpresa)
    {
        DocumentoMascarado sut = (DocumentoMascarado)$"PIX {cnpjOutraEmpresa}";

        sut.MencionaCnpj(cnpj).Should().BeFalse();
    }
}
