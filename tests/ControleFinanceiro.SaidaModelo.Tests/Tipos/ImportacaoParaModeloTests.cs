using AutoFixture.Xunit2;
using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Respostas;
using CSharpFunctionalExtensions;
using System.Globalization;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

public sealed class ImportacaoParaModeloTests
{
    [Theory, DomainAutoData]
    public void Serializar_Quando_Extrato_Deve_TerSomenteOsCamposPermitidos(ExtratoImportadoDto importado)
    {
        ExtratoImportadoDto semAvisos = importado with { PeriodoNaoImportado = Maybe<Periodo>.None, SomaPeriodo = Result.Success() };

        JsonObject json = ImportacaoParaModelo.DoExtrato(LayoutArquivoImportacao.C6ContaCsv, semAvisos).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo(
            "layout", "banco", "periodo", "conta_nova", "lidas", "novas", "ja_existentes", "beneficiarios_sem_alias", "resumo");
    }

    [Theory, DomainAutoData]
    public void Serializar_Quando_Extrato_Deve_LevarOLayoutOBancoOPeriodoEAsContagens(ExtratoImportadoDto importado)
    {
        JsonObject json = ImportacaoParaModelo.DoExtrato(LayoutArquivoImportacao.C6ContaCsv, importado).Serializar();

        json.Texto("layout").Should().Be(LayoutArquivoImportacao.C6ContaCsv);
        json.Texto("banco").Should().Be(importado.Banco.Name);
        Periodo(json, "periodo").Should().Be((importado.Periodo.Inicio, importado.Periodo.Fim));
        json["conta_nova"]!.GetValue<bool>().Should().Be(importado.ContaNova);
        json["lidas"]!.GetValue<int>().Should().Be(importado.Lidas);
        json["novas"]!.GetValue<int>().Should().Be(importado.Novas);
        json["ja_existentes"]!.GetValue<int>().Should().Be(importado.JaExistentes);
        json["beneficiarios_sem_alias"]!.GetValue<int>().Should().Be(importado.BeneficiariosSemAlias);
    }

    [Theory, DomainAutoData]
    public void Serializar_Quando_ExtratoComPeriodoNaoImportado_Deve_LevarOPeriodo(ExtratoImportadoDto importado, Periodo naoImportado)
    {
        JsonObject json = ImportacaoParaModelo
            .DoExtrato(LayoutArquivoImportacao.C6ContaCsv, importado with { PeriodoNaoImportado = naoImportado })
            .Serializar();

        Periodo(json, "periodo_nao_importado").Should().Be((naoImportado.Inicio, naoImportado.Fim));
    }

    [Theory, DomainAutoData]
    public void Serializar_Quando_SomaDoPeriodoNaoFecha_Deve_LevarOAvisoFixoSemOsValores(ExtratoImportadoDto importado)
    {
        ExtratoImportadoDto naoFecha = importado with { SomaPeriodo = Result.Failure("A soma de R$ 10,00 não fecha com R$ 12,00.") };

        JsonObject json = ImportacaoParaModelo.DoExtrato(LayoutArquivoImportacao.C6ContaCsv, naoFecha).Serializar();

        json["avisos"]!.AsArray().Select(aviso => aviso!.GetValue<string>()).Should().ContainSingle()
            .Which.Should().StartWith("A soma das transações gravadas no período não fecha").And.NotContain("R$");
    }

    [Theory, DomainAutoData]
    public void Serializar_Quando_Fatura_Deve_TerSomenteOsCamposPermitidos(Fatura fatura, FaturaImportadaDto importada)
    {
        FaturaImportadaDto semAvisos = importada with { PagamentoFaturaAnterior = Result.Success(), VencimentoCicloCartoes = Result.Success() };

        JsonObject json = ImportacaoParaModelo.DaFatura(LayoutArquivoImportacao.C6CartaoCsv, fatura, semAvisos).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo(
            "layout", "banco", "periodo", "vencimento", "cartoes", "lidas", "novas", "ja_existentes", "beneficiarios_sem_alias", "resumo");
        json["cartoes"]!.AsArray().Should().OnlyContain(cartao => cartao!.AsObject().Select(campo => campo.Key).SequenceEqual(
            new[] { "final", "lidas", "novas", "ja_existentes", "despesas_parceladas", "despesas_adiadas" }));
    }

    [Theory, DomainAutoData]
    public void Serializar_Quando_Fatura_Deve_LevarCadaCartaoESomarAsContagens(Fatura fatura, FaturaImportadaDto importada)
    {
        JsonObject json = ImportacaoParaModelo.DaFatura(LayoutArquivoImportacao.C6CartaoCsv, fatura, importada).Serializar();

        json["cartoes"]!.AsArray().Select(cartao => cartao!.AsObject().Texto("final"))
            .Should().Equal(importada.Cartoes.Select(cartao => (string)cartao.Sufixo));
        json["lidas"]!.GetValue<int>().Should().Be(importada.Cartoes.Sum(cartao => cartao.Lidas));
        json["novas"]!.GetValue<int>().Should().Be(importada.Cartoes.Sum(cartao => cartao.Novas));
        json["ja_existentes"]!.GetValue<int>().Should().Be(importada.Cartoes.Sum(cartao => cartao.JaExistentes));
    }

    [Theory, DomainAutoData]
    public void Serializar_Quando_Fatura_Deve_LevarOPeriodoDeTodosOsCartoes(Fatura fatura, FaturaImportadaDto importada)
    {
        JsonObject json = ImportacaoParaModelo.DaFatura(LayoutArquivoImportacao.C6CartaoCsv, fatura, importada).Serializar();

        Periodo(json, "periodo").Should().Be((fatura.Periodo.Inicio, fatura.Periodo.Fim));
    }

    [Theory, DomainAutoData]
    public void Serializar_Quando_Fatura_Deve_LevarOVencimento(Fatura fatura, FaturaImportadaDto importada)
    {
        JsonObject json = ImportacaoParaModelo.DaFatura(LayoutArquivoImportacao.C6CartaoCsv, fatura, importada).Serializar();

        DateOnly.Parse(json.Texto("vencimento"), CultureInfo.InvariantCulture).Should().Be(importada.Vencimento);
    }

    [Theory, DomainAutoData]
    public void Serializar_Quando_AvisosDaFatura_Deve_LevarOTextoDeCadaUmNaOrdem(Fatura fatura, FaturaImportadaDto importada)
    {
        FaturaImportadaDto comAvisos = importada with
        {
            PagamentoFaturaAnterior = Result.Failure("Aviso fixo do pagamento."),
            VencimentoCicloCartoes = Result.Failure("Aviso fixo do ciclo."),
        };

        JsonObject json = ImportacaoParaModelo.DaFatura(LayoutArquivoImportacao.C6CartaoCsv, fatura, comAvisos).Serializar();

        json["avisos"]!.AsArray().Select(aviso => aviso!.GetValue<string>()).Should().Equal("Aviso fixo do pagamento.", "Aviso fixo do ciclo.");
    }

    // Os avisos saem do Result do domínio: com faturas e cartões diferentes, o texto que vai ao modelo tem de ser o mesmo,
    // sem nenhum dado da fatura, do cartão ou do vencimento.
    [Theory, DomainAutoData]
    public void Serializar_Quando_AvisosReaisDoDominio_Deve_LevarSempreOMesmoTextoFixo(
        Fatura fatura,
        Fatura outraFatura,
        Cartao cartao,
        Cartao outroCartao,
        FaturaImportadaDto importada)
    {
        string[] avisos = AvisosReais(fatura, cartao, importada);

        string[] outrosAvisos = AvisosReais(outraFatura, outroCartao, importada);

        avisos.Should().Equal(
            "A fatura não traz o pagamento da fatura anterior: se não é a primeira fatura do cartão, confira se o layout do banco mudou.",
            "O vencimento da fatura não fecha com o dia de vencimento cadastrado no cartão: confira a data do vencimento e o ciclo do cartão.");
        outrosAvisos.Should().Equal(avisos);
    }

    [Theory, DomainAutoData]
    public void Serializar_Quando_AvisoComDocumento_Deve_MascararODocumento(Fatura fatura, FaturaImportadaDto importada, DocumentosDeTeste documentos)
    {
        FaturaImportadaDto comAviso = importada with
        {
            PagamentoFaturaAnterior = Result.Failure($"Aviso com o CPF {documentos.Em(FormaDocumento.CpfPuro)}."),
            VencimentoCicloCartoes = Result.Success(),
        };

        JsonObject json = ImportacaoParaModelo.DaFatura(LayoutArquivoImportacao.C6CartaoCsv, fatura, comAviso).Serializar();

        json["avisos"]!.AsArray().Select(aviso => aviso!.GetValue<string>()).Should().Equal($"Aviso com o CPF {documentos.Mascarado(FormaDocumento.CpfPuro)}.");
    }

    [Theory, UsuarioUnicoAutoData]
    public void ComCandidatos_Deve_LevarOsCandidatosSemMudarOResumo(
        ExtratoImportadoDto importado,
        [Frozen] VencimentoFatura vencimento,
        Cartao cartao,
        CenarioPagamentoFatura cenario,
        LancamentoConta compra,
        LancamentoConta linhaSaida)
    {
        ImportacaoParaModelo importacao = ImportacaoParaModelo.DoExtrato(LayoutArquivoImportacao.C6ContaCsv, importado);
        CandidatoPagamentoFaturaDto candidatoDto = cenario.CandidatoPagamentoFaturaUnico(cartao, vencimento, compra, linhaSaida);

        JsonObject json = importacao.ComCandidatos([candidatoDto.ParaModelo()]).Serializar();

        new ImportacaoLida(json).CandidatosPagamentoFatura.Should().ContainSingle().Which.Transacao.Id.Should().Be(candidatoDto.Saida.Id.Value);
        json.Texto("resumo").Should().Be(importacao.Resumo);
    }

    [Theory, DomainAutoData]
    public void ComCandidatos_Quando_SemCandidatos_Deve_OmitirOCampo(ExtratoImportadoDto importado)
    {
        JsonObject json = ImportacaoParaModelo.DoExtrato(LayoutArquivoImportacao.C6ContaCsv, importado).ComCandidatos(candidatos: []).Serializar();

        json.Should().NotContainKey("candidatos_pagamento_fatura");
    }

    [Fact]
    public void Serializar_Quando_Falha_Deve_TerSoOErro()
    {
        JsonObject json = ImportacaoParaModelo.Falha(ErrosParaModelo.Importacao.ArquivoNaoEncontrado).Serializar();

        json.Select(campo => campo.Key).Should().Equal("erro");
        ErroLido.DoEnvelope(json).Mensagem.Should().Be(ErrosParaModelo.Importacao.ArquivoNaoEncontrado.Mensagem);
    }

    [Theory, DomainAutoData]
    public void Serializar_Quando_FalhaComPendenciasDaFatura_Deve_LevarAsCategoriasEOsFinaisSemCartao(
        SufixoCartao semCartao,
        Cartao cartao,
        IReadOnlyList<Alias> beneficiarios,
        IReadOnlyList<Alias> categorias)
    {
        PendenciasFaturaDto pendencias = new(
            [new PendenciasFaturaDto.FinalCartao(semCartao, Maybe<Cartao>.None), new PendenciasFaturaDto.FinalCartao(cartao.Sufixo, cartao)],
            beneficiarios,
            categorias);

        JsonObject json = ImportacaoParaModelo
            .Falha(ErrosParaModelo.Importacao.CartoesNaoResolvidos, PendenciasImportacaoParaModelo.DaFatura(pendencias))
            .Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("erro", "pendencias");
        JsonObject lidas = json["pendencias"]!.AsObject();
        lidas.Select(campo => campo.Key).Should().Equal("categorias", "finais_sem_cartao");
        lidas["categorias"]!.GetValue<int>().Should().Be(categorias.Count);
        lidas["finais_sem_cartao"]!.AsArray().Select(final => final!.GetValue<string>()).Should().Equal((string)semCartao);
    }

    [Theory, DomainAutoData]
    public void Resumo_Quando_ExtratoComContaExistente_Deve_DescreverOArquivoEAsContagens(ExtratoImportadoDto importado)
    {
        ExtratoImportadoDto contaExistente = importado with { ContaNova = false, BeneficiariosSemAlias = 0 };

        string? resumo = ImportacaoParaModelo.DoExtrato(LayoutArquivoImportacao.C6ContaCsv, contaExistente).Resumo;

        resumo.Should().Be(
            $"Importa o extrato c6-conta-csv da conta final {importado.SufixoConta} do {importado.Banco.Name}, de {Data(importado.Periodo.Inicio)} a {Data(importado.Periodo.Fim)}: "
            + $"{importado.Lidas} lidas, {importado.Novas} novas e {importado.JaExistentes} já existentes.");
    }

    [Theory, DomainAutoData]
    public void Resumo_Quando_ExtratoComContaNova_Deve_DizerQueCriaAConta(ExtratoImportadoDto importado)
    {
        ExtratoImportadoDto contaNova = importado with { ContaNova = true, TipoConta = TipoConta.ContaCorrente, BeneficiariosSemAlias = 0 };

        string? resumo = ImportacaoParaModelo.DoExtrato(LayoutArquivoImportacao.C6ContaCsv, contaNova).Resumo;

        resumo.Should().EndWith($"; cria a conta corrente final {importado.SufixoConta} do {importado.Banco.Name}.");
    }

    [Theory, DomainAutoData]
    public void Resumo_Quando_UmBeneficiarioSemAlias_Deve_TerminarComOTextoNoSingular(ExtratoImportadoDto importado)
    {
        string? resumo = ImportacaoParaModelo.DoExtrato(LayoutArquivoImportacao.C6ContaCsv, importado with { BeneficiariosSemAlias = 1 }).Resumo;

        resumo.Should().EndWith("; 1 texto de beneficiário sem alias.");
    }

    [Theory, DomainAutoData]
    public void Resumo_Quando_FaturaComBeneficiariosSemAlias_Deve_TerminarComAContagem(Fatura fatura, FaturaImportadaDto importada)
    {
        FaturaImportadaDto comPendentes = importada with { BeneficiariosSemAlias = 3 };

        string? resumo = ImportacaoParaModelo.DaFatura(LayoutArquivoImportacao.C6CartaoCsv, fatura, comPendentes).Resumo;

        resumo.Should().EndWith("; 3 textos de beneficiário sem alias.");
    }

    [Theory, DomainAutoData]
    public void Resumo_Quando_Fatura_Deve_DescreverCadaCartaoSemOsIds(Fatura fatura, FaturaImportadaDto importada)
    {
        string? resumo = ImportacaoParaModelo.DaFatura(LayoutArquivoImportacao.C6CartaoCsv, fatura, importada).Resumo;

        FaturaImportadaDto.CartaoImportado cartao = importada.Cartoes[0];
        resumo.Should()
            .StartWith($"Importa a fatura c6-cartao-csv do {importada.Banco.Name} com vencimento em {importada.Vencimento:dd/MM/yyyy}, de ")
            .And.Contain($"cartão final {cartao.Sufixo}, {cartao.Lidas} lidas, {cartao.Novas} novas e {cartao.JaExistentes} já existentes, ")
            .And.NotContain(cartao.IdImportacao.Value.ToString())
            .And.NotContain(cartao.IdCartao.Value.ToString());
    }

    [Theory, DomainAutoData]
    public void ConfereResumo_Quando_ResumoDaPrevia_Deve_RetornarVerdadeiro(ExtratoImportadoDto importado)
    {
        ImportacaoParaModelo importacao = ImportacaoParaModelo.DoExtrato(LayoutArquivoImportacao.C6ContaCsv, importado);

        importacao.ConfereResumo(importacao.Resumo!).Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void ConfereResumo_Quando_OutroFinalDeConta_Deve_RetornarFalso(ExtratoImportadoDto importado, SufixoConta outroFinal)
    {
        string resumo = ImportacaoParaModelo.DoExtrato(LayoutArquivoImportacao.MercadoPagoContaCsv, importado).Resumo!;
        ImportacaoParaModelo outraConta = ImportacaoParaModelo.DoExtrato(
            LayoutArquivoImportacao.MercadoPagoContaCsv,
            importado with { SufixoConta = outroFinal });

        outraConta.ConfereResumo(resumo).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void ConfereResumo_Quando_OutraContagem_Deve_RetornarFalso(ExtratoImportadoDto importado)
    {
        string resumo = ImportacaoParaModelo.DoExtrato(LayoutArquivoImportacao.C6ContaCsv, importado).Resumo!;
        ImportacaoParaModelo repetida = ImportacaoParaModelo.DoExtrato(
            LayoutArquivoImportacao.C6ContaCsv,
            importado with { Novas = 0, JaExistentes = importado.Lidas });

        repetida.ConfereResumo(resumo).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void ConfereResumo_Quando_AliasCadastradoDepoisDaPrevia_Deve_RetornarFalso(ExtratoImportadoDto importado)
    {
        ExtratoImportadoDto previa = importado with { BeneficiariosSemAlias = 2 };
        string resumo = ImportacaoParaModelo.DoExtrato(LayoutArquivoImportacao.C6ContaCsv, previa).Resumo!;
        ImportacaoParaModelo confirmacao = ImportacaoParaModelo.DoExtrato(LayoutArquivoImportacao.C6ContaCsv, previa with { BeneficiariosSemAlias = 1 });

        confirmacao.ConfereResumo(resumo).Should().BeFalse();
    }

    /// <summary>
    /// Os avisos que a fatura gerada e o cartão de fato produzem: a fatura gerada não traz o pagamento da anterior, e o
    /// vencimento um dia antes do dia do cartão sai do ciclo.
    /// </summary>
    private static string[] AvisosReais(Fatura fatura, Cartao cartao, FaturaImportadaDto importada)
    {
        VencimentoFatura foraCiclo = (VencimentoFatura)cartao.VencimentoNoMes(fatura.Vencimento.Mes).Value.AddDays(-1);
        FaturaImportadaDto comAvisos = importada with
        {
            PagamentoFaturaAnterior = fatura.ConferirPagamentoAnterior(),
            VencimentoCicloCartoes = cartao.ConferirVencimento(foraCiclo),
        };

        JsonObject json = ImportacaoParaModelo.DaFatura(LayoutArquivoImportacao.C6CartaoCsv, fatura, comAvisos).Serializar();
        return json["avisos"]!.AsArray().Select(aviso => aviso!.GetValue<string>()).ToArray();
    }

    private static (DateOnly Inicio, DateOnly Fim) Periodo(JsonObject json, string campo)
    {
        JsonObject periodo = json[campo]!.AsObject();
        DateOnly inicio = DateOnly.Parse(periodo.Texto("inicio"), CultureInfo.InvariantCulture);
        DateOnly fim = DateOnly.Parse(periodo.Texto("fim"), CultureInfo.InvariantCulture);
        return (inicio, fim);
    }

    private static string Data(DateOnly data) => data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
}
