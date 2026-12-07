using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

namespace ControleFinanceiro.Domain.Tests.Transacoes;

public sealed class TransacaoContaTests
{
    [Theory, UsuarioUnicoAutoData]
    public void TextoBeneficiario_Quando_Saida_Deve_SerAContraparte(TransacoesDeTeste transacoes, LancamentoConta lancamento, string contraparte)
    {
        TransacaoConta transacao = transacoes.DaConta(lancamento.SemCategoria().ComoSaida().ComTextos(lancamento.Descricao, contraparte));

        transacao.TextoBeneficiario.Should().Be(contraparte);
    }

    [Theory, UsuarioUnicoAutoData]
    public void TextoBeneficiario_Quando_SaidaSemContraparte_Deve_SerNulo(TransacoesDeTeste transacoes, LancamentoConta lancamento)
    {
        TransacaoConta transacao = transacoes.DaConta(lancamento.SemCategoria().ComoSaida().ComTextos(lancamento.Descricao, contraparte: null));

        transacao.TextoBeneficiario.Should().BeNull();
    }

    [Theory, UsuarioUnicoAutoData]
    public void TextoBeneficiario_Quando_Entrada_Deve_SerNulo(TransacoesDeTeste transacoes, LancamentoConta lancamento)
    {
        TransacaoConta transacao = transacoes.DaConta(lancamento.SemCategoria().ComoEntrada());

        transacao.TextoBeneficiario.Should().BeNull();
    }

    [Theory, UsuarioUnicoAutoData]
    public void AliasTextoBeneficiario_Deve_SerODoLancamento(TransacoesDeTeste transacoes, LancamentoConta lancamento)
    {
        LancamentoConta saida = lancamento.SemCategoria().ComoSaida();

        TransacaoConta transacao = transacoes.DaConta(saida);

        transacao.AliasTextoBeneficiario.Should().Be(saida.AliasTextoBeneficiario);
    }

    [Theory, UsuarioUnicoAutoData]
    public void TemDocumento_Quando_DocumentoNaDescricao_Deve_SerVerdadeiro(
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento,
        DocumentosDeTeste documentos)
    {
        TransacaoConta transacao = transacoes.SaidaDaConta(lancamento, $"PIX ENVIADO {documentos.Em(FormaDocumento.CpfPuro)}", contraparte: null);

        transacao.TemDocumento.Should().BeTrue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void TemDocumento_Quando_DocumentoNaContraparte_Deve_SerVerdadeiro(
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento,
        DocumentosDeTeste documentos)
    {
        TransacaoConta transacao = transacoes.SaidaDaConta(lancamento, "PIX ENVIADO", documentos.Em(FormaDocumento.CnpjComPontuacao));

        transacao.TemDocumento.Should().BeTrue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void TemDocumento_Quando_SemDocumento_Deve_SerFalso(TransacoesDeTeste transacoes, LancamentoConta lancamento)
    {
        TransacaoConta transacao = transacoes.SaidaDaConta(lancamento, "PIX ENVIADO", "FULANO FICTICIO");

        transacao.TemDocumento.Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void DescricaoEContraparteSemDocumentos_Quando_DocumentoNosDois_Deve_JuntarOsTextosSemEles(
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento,
        DocumentosDeTeste documentos)
    {
        TransacaoConta transacao = transacoes.SaidaDaConta(
            lancamento,
            $"PIX ENVIADO {documentos.Em(FormaDocumento.CpfComPontuacao)}",
            $"Fulano Fictício {documentos.Em(FormaDocumento.CnpjPuro)}");

        transacao.DescricaoEContraparteSemDocumentos.Should().Be((TextoNormalizado)"PIX ENVIADO FULANO FICTICIO");
    }

    [Theory, UsuarioUnicoAutoData]
    public void DescricaoEContraparteSemDocumentos_Quando_SemContraparte_Deve_SerADescricao(TransacoesDeTeste transacoes, LancamentoConta lancamento)
    {
        TransacaoConta transacao = transacoes.SaidaDaConta(lancamento, "Pix enviado", contraparte: null);

        transacao.DescricaoEContraparteSemDocumentos.Should().Be((TextoNormalizado)"PIX ENVIADO");
    }
}
