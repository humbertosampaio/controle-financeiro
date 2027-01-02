using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Documentos;
using ControleFinanceiro.Tests.Shared.Transacoes;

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

    [Theory]
    [InlineUsuarioUnicoAutoData(-5)]
    [InlineUsuarioUnicoAutoData(0)]
    [InlineUsuarioUnicoAutoData(5)]
    public void PodeSerTransferenciaPropriaPara_Quando_EntradaDeOutraContaEmDataProxima_Deve_SerVerdadeiro(
        int diasDepois,
        TransacoesDeTeste transacoes,
        ContaBancaria outraConta,
        LancamentoConta lancamento)
    {
        LancamentoConta saida = lancamento.SemCategoria().ComoSaida();
        TransacaoConta entrada = transacoes.CopiarParaConta(outraConta).DaConta(saida.MontarEntradaTransferencia(diasDepois));

        transacoes.DaConta(saida).PodeSerTransferenciaPropriaPara(entrada).Should().BeTrue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void PodeSerTransferenciaPropriaPara_Quando_EntradaNoAnoSeguinte_Deve_SerVerdadeiro(
        TransacoesDeTeste transacoes,
        ContaBancaria outraConta,
        LancamentoConta lancamento)
    {
        DateOnly ultimoDiaAno = new(2025, 12, 31);
        LancamentoConta saida = lancamento.NaContaComValor(ultimoDiaAno, lancamento.ComoSaida().Valor);
        TransacaoConta entrada = transacoes.CopiarParaConta(outraConta).DaConta(saida.MontarEntradaTransferencia(diasDepois: 3));

        transacoes.DaConta(saida).PodeSerTransferenciaPropriaPara(entrada).Should().BeTrue();
    }

    [Theory]
    [InlineUsuarioUnicoAutoData(-6)]
    [InlineUsuarioUnicoAutoData(6)]
    public void PodeSerTransferenciaPropriaPara_Quando_ForaDaTolerancia_Deve_SerFalso(
        int diasDepois,
        TransacoesDeTeste transacoes,
        ContaBancaria outraConta,
        LancamentoConta lancamento)
    {
        LancamentoConta saida = lancamento.SemCategoria().ComoSaida();
        TransacaoConta entrada = transacoes.CopiarParaConta(outraConta).DaConta(saida.MontarEntradaTransferencia(diasDepois));

        transacoes.DaConta(saida).PodeSerTransferenciaPropriaPara(entrada).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void PodeSerTransferenciaPropriaPara_Quando_MesmaConta_Deve_SerFalso(TransacoesDeTeste transacoes, LancamentoConta lancamento)
    {
        LancamentoConta saida = lancamento.SemCategoria().ComoSaida();
        TransacaoConta entrada = transacoes.DaConta(saida.MontarEntradaTransferencia(diasDepois: 0));

        transacoes.DaConta(saida).PodeSerTransferenciaPropriaPara(entrada).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void PodeSerTransferenciaPropriaPara_Quando_ValorDiferente_Deve_SerFalso(
        TransacoesDeTeste transacoes,
        ContaBancaria outraConta,
        LancamentoConta lancamento)
    {
        LancamentoConta saida = lancamento.SemCategoria().ComoSaida();
        decimal valorComUmCentavoAMais = decimal.Abs(saida.Valor) + 0.01m;
        TransacaoConta entrada = transacoes
            .CopiarParaConta(outraConta)
            .DaConta(saida.NaContaComValor(saida.Data, valorComUmCentavoAMais));

        transacoes.DaConta(saida).PodeSerTransferenciaPropriaPara(entrada).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void PodeSerTransferenciaPropriaPara_Quando_DuasSaidas_Deve_SerFalso(
        TransacoesDeTeste transacoes,
        ContaBancaria outraConta,
        LancamentoConta lancamento)
    {
        LancamentoConta saida = lancamento.SemCategoria().ComoSaida();
        TransacaoConta saidaOutraConta = transacoes.CopiarParaConta(outraConta).DaConta(saida);

        transacoes.DaConta(saida).PodeSerTransferenciaPropriaPara(saidaOutraConta).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void PodeSerTransferenciaPropriaPara_Quando_DuasEntradas_Deve_SerFalso(
        TransacoesDeTeste transacoes,
        ContaBancaria outraConta,
        LancamentoConta lancamento)
    {
        LancamentoConta entrada = lancamento.SemCategoria().ComoEntrada();
        TransacaoConta entradaOutraConta = transacoes.CopiarParaConta(outraConta).DaConta(entrada);

        transacoes.DaConta(entrada).PodeSerTransferenciaPropriaPara(entradaOutraConta).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void PodeSerTransferenciaPropriaPara_Quando_SaidaEEntradaInvertidas_Deve_SerFalso(
        TransacoesDeTeste transacoes,
        ContaBancaria outraConta,
        LancamentoConta lancamento)
    {
        LancamentoConta saida = lancamento.SemCategoria().ComoSaida();
        TransacaoConta entrada = transacoes.CopiarParaConta(outraConta).DaConta(saida.MontarEntradaTransferencia(diasDepois: 0));

        entrada.PodeSerTransferenciaPropriaPara(transacoes.DaConta(saida)).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void MencionaCnpj_Quando_CnpjNaDescricao_Deve_SerVerdadeiro(TransacoesDeTeste transacoes, LancamentoConta lancamento, Cnpj cnpj)
    {
        TransacaoConta transacao = transacoes.SaidaDaConta(lancamento, $"PIX ENVIADO {cnpj}", contraparte: null);

        transacao.MencionaCnpj(cnpj).Should().BeTrue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void MencionaCnpj_Quando_CnpjNaContraparte_Deve_SerVerdadeiro(TransacoesDeTeste transacoes, LancamentoConta lancamento, Cnpj cnpj)
    {
        TransacaoConta transacao = transacoes.SaidaDaConta(lancamento, "PIX ENVIADO", cnpj);

        transacao.MencionaCnpj(cnpj).Should().BeTrue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void MencionaCnpj_Quando_SemOCnpj_Deve_SerFalso(TransacoesDeTeste transacoes, LancamentoConta lancamento, Cnpj cnpj)
    {
        TransacaoConta transacao = transacoes.SaidaDaConta(lancamento, "PIX ENVIADO", contraparte: null);

        transacao.MencionaCnpj(cnpj).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void TemMesmosDadosQue_Quando_OutrosTextosHoraEIdentidade_Deve_SerVerdadeiro(
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento,
        Contraparte contraparte,
        TextoObrigatorio outraDescricao,
        TextoObrigatorio outroTexto,
        TimeOnly outraHora,
        IdentidadeLancamento outraIdentidade)
    {
        LancamentoConta linha = lancamento.SemCategoria().ComContraparte(contraparte);
        LancamentoConta outraLinha = linha
            .ComTextos(outraDescricao, contraparte: null)
            .ComContraparte(Contraparte.DeMesmaTitularidade(outroTexto, contraparte.Ispb))
            .ComHora(outraHora)
            .ComIdentidade(outraIdentidade);

        transacoes.DaConta(linha).TemMesmosDadosQue(transacoes.DaConta(outraLinha)).Should().BeTrue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void TemMesmosDadosQue_Quando_OutraConta_Deve_SerFalso(TransacoesDeTeste transacoes, ContaBancaria outraConta, LancamentoConta lancamento)
    {
        LancamentoConta linha = lancamento.SemCategoria();

        transacoes.DaConta(linha).TemMesmosDadosQue(transacoes.CopiarParaConta(outraConta).DaConta(linha)).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void TemMesmosDadosQue_Quando_OutraData_Deve_SerFalso(TransacoesDeTeste transacoes, LancamentoConta lancamento)
    {
        LancamentoConta linha = lancamento.SemCategoria();
        LancamentoConta noDiaSeguinte = linha.NaContaComValor(linha.Data.AddDays(1), linha.Valor);

        transacoes.DaConta(linha).TemMesmosDadosQue(transacoes.DaConta(noDiaSeguinte)).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void TemMesmosDadosQue_Quando_OutroValorDeMesmoSinal_Deve_SerFalso(TransacoesDeTeste transacoes, LancamentoConta lancamento)
    {
        LancamentoConta saida = lancamento.SemCategoria().ComoSaida();
        LancamentoConta comUmCentavoAMais = saida.NaContaComValor(saida.Data, saida.Valor - 0.01m);

        transacoes.DaConta(saida).TemMesmosDadosQue(transacoes.DaConta(comUmCentavoAMais)).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void TemMesmosDadosQue_Quando_SinalInvertido_Deve_SerFalso(TransacoesDeTeste transacoes, LancamentoConta lancamento)
    {
        LancamentoConta saida = lancamento.SemCategoria().ComoSaida();
        LancamentoConta entrada = saida.MontarEntradaTransferencia(diasDepois: 0);

        transacoes.DaConta(saida).TemMesmosDadosQue(transacoes.DaConta(entrada)).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void TemMesmosDadosQue_Quando_ContraparteDeOutraTitularidade_Deve_SerFalso(
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento,
        TextoObrigatorio texto)
    {
        LancamentoConta linha = lancamento.SemCategoria().ComContraparte(Contraparte.DoTexto(texto));
        LancamentoConta deOutraTitularidade = linha.ComContraparte(Contraparte.DeOutraTitularidade(texto));

        transacoes.DaConta(linha).TemMesmosDadosQue(transacoes.DaConta(deOutraTitularidade)).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void TemMesmosDadosQue_Quando_ContraparteDeOutroBanco_Deve_SerFalso(
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento,
        Contraparte contraparte,
        Ispb outroIspb)
    {
        LancamentoConta linha = lancamento.SemCategoria().ComContraparte(contraparte);
        LancamentoConta deOutroBanco = linha.ComContraparte(Contraparte.DeMesmaTitularidade(contraparte.Texto, outroIspb));

        transacoes.DaConta(linha).TemMesmosDadosQue(transacoes.DaConta(deOutroBanco)).Should().BeFalse();
    }
}
