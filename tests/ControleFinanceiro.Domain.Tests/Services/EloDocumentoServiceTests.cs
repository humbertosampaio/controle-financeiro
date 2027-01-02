using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Documentos;
using ControleFinanceiro.Tests.Shared.Transacoes;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class EloDocumentoServiceTests
{
    [Theory, UsuarioUnicoAutoData]
    public void IdentificaBeneficiarioApenasPeloDocumento_Quando_ApenasODocumentoNaDescricao_Deve_SerVerdadeiro(
        Beneficiario beneficiario,
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        DocumentosDeTeste documentos)
    {
        Transacao transacao = transacoes.SaidaDaConta(linha, $"PIX ENVIADO {documentos.Em(FormaDocumento.CpfPuro)}", contraparte: null);

        bool result = EloDocumentoService.IdentificaBeneficiarioApenasPeloDocumento(transacao, beneficiario);

        result.Should().BeTrue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void IdentificaBeneficiarioApenasPeloDocumento_Quando_ApenasODocumentoNaContraparte_Deve_SerVerdadeiro(
        Beneficiario beneficiario,
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        DocumentosDeTeste documentos)
    {
        Transacao transacao = transacoes.SaidaDaConta(linha, "PIX ENVIADO", documentos.Em(FormaDocumento.CnpjComPontuacao));

        bool result = EloDocumentoService.IdentificaBeneficiarioApenasPeloDocumento(transacao, beneficiario);

        result.Should().BeTrue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void IdentificaBeneficiarioApenasPeloDocumento_Quando_NomeTambemNoTexto_Deve_SerFalso(
        Beneficiario beneficiario,
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        DocumentosDeTeste documentos)
    {
        string nomeMinusculo = beneficiario.Nome.Value.ToLowerInvariant();
        Transacao transacao = transacoes.SaidaDaConta(linha, $"PIX {nomeMinusculo} {documentos.Em(FormaDocumento.CpfPuro)}", contraparte: null);

        bool result = EloDocumentoService.IdentificaBeneficiarioApenasPeloDocumento(transacao, beneficiario);

        result.Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void IdentificaBeneficiarioApenasPeloDocumento_Quando_AliasNaContraparte_Deve_SerFalso(
        [Frozen] Alias alias,
        Beneficiario beneficiario,
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        DocumentosDeTeste documentos)
    {
        Transacao transacao = transacoes.SaidaDaConta(linha, $"PIX ENVIADO {documentos.Em(FormaDocumento.CpfPuro)}", alias.TextoOriginal);

        bool result = EloDocumentoService.IdentificaBeneficiarioApenasPeloDocumento(transacao, beneficiario);

        result.Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void IdentificaBeneficiarioApenasPeloDocumento_Quando_TransacaoSemDocumento_Deve_SerFalso(
        Beneficiario beneficiario,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        Transacao transacao = transacoes.SaidaDaConta(linha, "PIX ENVIADO", contraparte: null);

        bool result = EloDocumentoService.IdentificaBeneficiarioApenasPeloDocumento(transacao, beneficiario);

        result.Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void IdentificaBeneficiarioApenasPeloDocumento_Quando_TransacaoDeOutroUsuario_Deve_LancarExcecao(
        Beneficiario beneficiario,
        [Frozen] IdUsuario idOutroUsuario,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        Transacao transacao = transacoes.DaConta(linha.SemCategoria());
        // O [Frozen] vem depois do beneficiário: só a transação é do outro usuário.
        transacao.IdUsuario.Should().Be(idOutroUsuario);

        Action act = () => EloDocumentoService.IdentificaBeneficiarioApenasPeloDocumento(transacao, beneficiario);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transacao");
    }
}
