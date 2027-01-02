using AutoFixture.Xunit2;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations;
using ControleFinanceiro.Tests.Shared.Documentos;
using ControleFinanceiro.Tests.Shared.PagamentosFatura;
using ControleFinanceiro.Tests.Shared.Respostas;
using ControleFinanceiro.Tests.Shared.Transacoes;
using CSharpFunctionalExtensions;
using System.Globalization;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

public sealed class VinculoParaModeloTests
{
    [Theory]
    [InlineUsuarioUnicoAutoData(false)]
    [InlineUsuarioUnicoAutoData(true)]
    public void Serializar_Deve_TerSomenteOsCamposPermitidos(
        bool refazVinculoDesfeito,
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento)
    {
        Transacao transacao = Vincular(despesa, transacoes, lancamento);

        JsonObject json = VinculoParaModelo.De(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("transacao", "despesa", "valorProjetado", "resumo");
    }

    [Theory, UsuarioUnicoAutoData]
    public void Serializar_Deve_LevarADespesaPagaPelaTransacaoEOValorProjetado(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento)
    {
        Transacao transacao = Vincular(despesa, transacoes, lancamento);

        JsonObject json = VinculoParaModelo.De(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false).Serializar();

        VinculoLido vinculo = new(json);
        vinculo.Transacao.Id.Should().Be(transacao.Id.Value);
        vinculo.Despesa.Id.Should().Be(despesa.Id.Value);
        vinculo.Despesa.Mes.Should().Be(despesa.MesReferencia.ToString());
        vinculo.Despesa.Status.Should().Be(StatusPagamento.Pago.Name);
        vinculo.ValorProjetado.Should().Be(despesa.Pagamento.ValorProjetado);
        vinculo.Resumo.Should().Be(VinculoParaModelo.De(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false).Resumo);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Serializar_Quando_CompraCobraAParcela_Deve_LevarAParcelaPendenteComOValorCobrado(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento)
    {
        Transacao transacao = Cobrar(despesa, cartao, transacoes, lancamento);

        JsonObject json = VinculoParaModelo.De(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false).Serializar();

        VinculoLido vinculo = new(json);
        vinculo.Despesa.Status.Should().Be(StatusPagamento.Pendente.Name);
        vinculo.Despesa.Valor.Should().Be(transacao.ValorAbsoluto);
        vinculo.Despesa.Mes.Should().Be(despesa.Parcelas[^1].MesReferencia.ToString());
    }

    [Fact]
    public void Serializar_Quando_Falha_Deve_TerSoOErro()
    {
        JsonObject json = VinculoParaModelo.Falha(ErrosParaModelo.Vinculo.ResumoDivergente).Serializar();

        json.Select(campo => campo.Key).Should().Equal("erro");
        ErroLido.DoEnvelope(json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.ResumoDivergente.Mensagem);
    }

    [Theory, UsuarioUnicoTextoSemDocumentoAutoData]
    public void Resumo_Quando_SaidaPagaASimples_Deve_TerASaidaEADespesaEmBlocos(DespesaSimples despesa, TransacoesDeTeste transacoes, LancamentoConta lancamento)
    {
        Transacao transacao = Vincular(despesa, transacoes, lancamento);

        string? resumo = VinculoParaModelo.De(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false).Resumo;

        resumo.Should().Be(ComEspacosComuns(
            "Saída\n"
            + $"Valor: {transacao.ValorAbsoluto}\n"
            + $"Data: {transacao.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}\n"
            + $"Descrição: {transacao.Descricao}\n"
            + $"Contraparte: {transacao.Contraparte.Texto}\n"
            + "\n"
            + "Despesa\n"
            + $"Valor previsto: {despesa.Pagamento.ValorProjetado}\n"
            + $"Mês de referência: {despesa.MesReferencia}\n"
            + $"Descrição: {despesa.Descricao}"));
    }

    [Theory, UsuarioUnicoAutoData]
    public void Resumo_Quando_TextosApenasSeparadores_Deve_DizerQueNaoHaDescricao(TransacoesDeTeste transacoes, LancamentoConta lancamento, Fixture fixture)
    {
        TextoObrigatorio semConteudo = (TextoObrigatorio)"---";
        fixture.Inject(semConteudo);
        DespesaSimples despesa = fixture.Create<DespesaSimples>();
        Transacao transacao = Vincular(despesa, transacoes, lancamento.ComTextos(semConteudo, semConteudo));

        string? resumo = VinculoParaModelo.De(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false).Resumo;

        resumo.Should().Contain("\nDescrição: (sem descrição)\n\nDespesa\n").And.EndWith("\nDescrição: (sem descrição)");
    }

    [Theory, UsuarioUnicoAutoData]
    public void Resumo_Quando_CompraSemContraparte_Deve_ComecarPorCompraSemALinhaDela(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento)
    {
        Transacao transacao = Cobrar(despesa, cartao, transacoes, lancamento);

        string? resumo = VinculoParaModelo.De(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false).Resumo;

        resumo.Should().StartWith("Compra\nValor: ").And.NotContain("Contraparte:");
    }

    [Theory, UsuarioUnicoAutoData]
    public void Resumo_Quando_RefazVinculoDesfeito_Deve_TerminarComOAviso(DespesaSimples despesa, TransacoesDeTeste transacoes, LancamentoConta lancamento)
    {
        Transacao transacao = Vincular(despesa, transacoes, lancamento);
        string? resumoSemAviso = VinculoParaModelo.De(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false).Resumo;

        string? resumo = VinculoParaModelo.De(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: true).Resumo;

        resumo.Should().Be($"{resumoSemAviso}\n\nAtenção: este vínculo já tinha sido desfeito e está sendo refeito.");
    }

    [Theory, UsuarioUnicoAutoData]
    public void Resumo_Quando_CompraEstornada_Deve_TerminarComOAvisoDoEstorno(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento)
    {
        TransacaoCartao compra = Cobrar(despesa, cartao, transacoes, lancamento);
        string? resumoSemEstorno = VinculoParaModelo.De(compra, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false).Resumo;
        Estornar(compra, despesa, cartao, transacoes, lancamento);

        string? resumo = VinculoParaModelo.De(compra, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false).Resumo;

        resumo.Should().Be($"{resumoSemEstorno}\n\nA compra foi estornada na mesma fatura, e a despesa fica estornada.");
    }

    [Theory, UsuarioUnicoAutoData]
    public void Resumo_Quando_EstornoCancelaAsParcelasSeguintes_Deve_TerminarDizendoIsso(
        [Frozen] Cartao cartao,
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento,
        Fixture fixture)
    {
        fixture.Inject((Parcela)(1, 3));
        DespesaParcelada despesa = fixture.Create<DespesaParcelada>();
        TransacaoCartao compra = Cobrar(despesa, cartao, transacoes, lancamento, numeroParcela: 1);
        Estornar(compra, despesa, cartao, transacoes, lancamento);

        string? resumo = VinculoParaModelo.De(compra, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false).Resumo;

        resumo.Should().EndWith("\n\nA compra foi estornada na mesma fatura, e a despesa fica estornada.\nAs parcelas seguintes ainda sem cobrança ficam canceladas.");
    }

    [Theory, UsuarioUnicoAutoData]
    public void Resumo_Quando_CompraEstornadaERefazVinculoDesfeito_Deve_TerminarComOAvisoDoVinculo(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento)
    {
        TransacaoCartao compra = Cobrar(despesa, cartao, transacoes, lancamento);
        Estornar(compra, despesa, cartao, transacoes, lancamento);

        string? resumo = VinculoParaModelo.De(compra, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: true).Resumo;

        resumo.Should().EndWith("\n\nA compra foi estornada na mesma fatura, e a despesa fica estornada.\nAtenção: este vínculo já tinha sido desfeito e está sendo refeito.");
    }

    [Theory, UsuarioUnicoAutoData]
    public void Serializar_Quando_CompraEstornada_Deve_ManterOsMesmosCampos(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento)
    {
        TransacaoCartao compra = Cobrar(despesa, cartao, transacoes, lancamento);
        TransacaoCartao estorno = Estornar(compra, despesa, cartao, transacoes, lancamento);

        JsonObject json = VinculoParaModelo.De(compra, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("transacao", "despesa", "valorProjetado", "resumo");
        new VinculoLido(json).Despesa.Status.Should().Be(StatusPagamento.Estornado.Name);
        json.ToJsonString().Should().NotContain(estorno.Id.Value.ToString());
    }

    [Theory, UsuarioUnicoAutoData]
    public void ConfereResumo_Quando_ResumoSemOAviso_Deve_NaoConferir(DespesaSimples despesa, TransacoesDeTeste transacoes, LancamentoConta lancamento)
    {
        Transacao transacao = Vincular(despesa, transacoes, lancamento);
        string resumoSemAviso = VinculoParaModelo.De(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false).Resumo!;

        VinculoParaModelo.De(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: true).ConfereResumo(resumoSemAviso).Should().BeFalse();
    }

    [Theory]
    [InlineUsuarioUnicoAutoData(FormaDocumento.CpfComPontuacao)]
    [InlineUsuarioUnicoAutoData(FormaDocumento.CnpjPuro)]
    [InlineUsuarioUnicoAutoData(FormaDocumento.CnpjComLetrasComPontuacao)]
    public void Resumo_Quando_TextosComDocumento_Deve_SairSemODocumento(
        FormaDocumento forma,
        DocumentosDeTeste documentos,
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento,
        Fixture fixture)
    {
        TextoObrigatorio comDocumento = (TextoObrigatorio)$"LOJA {documentos.Em(forma)}";
        fixture.Inject(comDocumento);
        DespesaSimples despesa = fixture.Create<DespesaSimples>();
        Transacao transacao = Vincular(despesa, transacoes, lancamento.ComTextos(comDocumento, $"FULANO {documentos.Em(forma)}"));

        string? resumo = VinculoParaModelo.De(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false).Resumo;

        resumo.Should().NotContain(documentos.Em(forma)).And.Contain($"LOJA {documentos.Mascarado(forma)}");
    }

    [Theory]
    [InlineUsuarioUnicoAutoData(FormaDocumento.CpfComPontuacao)]
    [InlineUsuarioUnicoAutoData(FormaDocumento.CnpjPuro)]
    public void Resumo_Quando_CaractereInvisivelParteODocumento_Deve_SairSemODocumento(
        FormaDocumento forma,
        DocumentosDeTeste documentos,
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento)
    {
        string documento = documentos.Em(forma);
        TextoObrigatorio descricao = (TextoObrigatorio)$"LOJA {documento[..5]}\u200b{documento[5..]}";
        Transacao transacao = Vincular(despesa, transacoes, lancamento.ComTextos(descricao, "FULANO"));

        string? resumo = VinculoParaModelo.De(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false).Resumo;

        resumo.Should().NotContain(documento).And.Contain($"LOJA {documentos.Mascarado(forma)}");
    }

    // Sem o caractere invisível, o dígito fica colado ao documento, e a máscara não o reconheceria mais.
    [Theory]
    [InlineUsuarioUnicoAutoData(FormaDocumento.CpfComPontuacao)]
    [InlineUsuarioUnicoAutoData(FormaDocumento.CnpjPuro)]
    public void Resumo_Quando_CaractereInvisivelSeparaODocumentoDeOutroDigito_Deve_SairSemODocumento(
        FormaDocumento forma,
        DocumentosDeTeste documentos,
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento)
    {
        string documento = documentos.Em(forma);
        TextoObrigatorio descricao = (TextoObrigatorio)$"LOJA {documento}\u200b7";
        Transacao transacao = Vincular(despesa, transacoes, lancamento.ComTextos(descricao, "FULANO"));

        string? resumo = VinculoParaModelo.De(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false).Resumo;

        resumo.Should().NotContain(documento).And.Contain($"LOJA {documentos.Mascarado(forma)}7");
    }

    /// <summary>A quebra de linha vira espaço, e o caractere que muda o que se lê sem aparecer (U+202E, U+200B) sai.</summary>
    [Theory]
    [InlineUsuarioUnicoAutoData("\n")]
    [InlineUsuarioUnicoAutoData("\r")]
    [InlineUsuarioUnicoAutoData("\r\n")]
    [InlineUsuarioUnicoAutoData("\u0085")]
    [InlineUsuarioUnicoAutoData("\u2028")]
    [InlineUsuarioUnicoAutoData("\u2029")]
    [InlineUsuarioUnicoAutoData("\v")]
    [InlineUsuarioUnicoAutoData("\f")]
    [InlineUsuarioUnicoAutoData("\u202e")]
    [InlineUsuarioUnicoAutoData("\u200b")]
    public void Resumo_Quando_TextoSimulaOutroCampo_Deve_FicarNaMesmaLinha(
        string separador,
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento,
        Fixture fixture)
    {
        string campoFalso = $" {separador}Valor previsto: R$ 1,00";
        fixture.Inject((TextoObrigatorio)$"LOJA{campoFalso}");
        DespesaSimples despesa = fixture.Create<DespesaSimples>();
        Transacao transacao = Vincular(despesa, transacoes, lancamento.ComTextos((TextoObrigatorio)$"PIX{campoFalso}", $"FULANO{campoFalso}"));

        string? resumo = VinculoParaModelo.De(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false).Resumo;

        resumo.Should().Contain("PIX Valor previsto: R$ 1,00").And.Contain("FULANO Valor previsto: R$ 1,00").And.Contain("LOJA Valor previsto: R$ 1,00");
    }

    // O resumo volta ao servidor nos argumentos da confirmação, e o cliente pode trocar um espaço por outro.
    [Theory, UsuarioUnicoAutoData]
    public void Resumo_Deve_TerSoEspacosComuns(DespesaSimples despesa, TransacoesDeTeste transacoes, LancamentoConta lancamento)
    {
        Transacao transacao = Vincular(despesa, transacoes, lancamento);

        string? resumo = VinculoParaModelo.De(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false).Resumo;

        resumo.Should().NotContain(EspacoNaoSeparavel);
    }

    [Theory, UsuarioUnicoAutoData]
    public void ConfereResumo_Quando_ResumoIgual_Deve_Conferir(DespesaSimples despesa, TransacoesDeTeste transacoes, LancamentoConta lancamento)
    {
        VinculoParaModelo vinculo = VinculoParaModelo.De(Vincular(despesa, transacoes, lancamento), despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false);

        vinculo.ConfereResumo(vinculo.Resumo!).Should().BeTrue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void ConfereResumo_Quando_EspacosNaoSeparaveisEPontasComEspacoEQuebraDeLinha_Deve_Conferir(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento)
    {
        VinculoParaModelo vinculo = VinculoParaModelo.De(Vincular(despesa, transacoes, lancamento), despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false);

        vinculo.ConfereResumo($" {vinculo.Resumo!.Replace(" ", EspacoNaoSeparavel, StringComparison.Ordinal)} \n").Should().BeTrue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void ConfereResumo_Quando_ResumoAlterado_Deve_NaoConferir(DespesaSimples despesa, TransacoesDeTeste transacoes, LancamentoConta lancamento)
    {
        VinculoParaModelo vinculo = VinculoParaModelo.De(Vincular(despesa, transacoes, lancamento), despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false);

        vinculo.ConfereResumo(vinculo.Resumo!.Replace("Despesa", "Despesas", StringComparison.Ordinal)).Should().BeFalse();
    }

    [Theory]
    [InlineUsuarioUnicoAutoData("\r\n")]
    [InlineUsuarioUnicoAutoData("\r")]
    public void ConfereResumo_Quando_OutroTipoDeQuebraDeLinha_Deve_Conferir(
        string quebraLinha,
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento)
    {
        VinculoParaModelo vinculo = VinculoParaModelo.De(Vincular(despesa, transacoes, lancamento), despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false);

        vinculo.ConfereResumo(vinculo.Resumo!.Replace("\n", quebraLinha, StringComparison.Ordinal)).Should().BeTrue();
    }

    /// <summary>
    /// As linhas juntadas por um espaço, a linha vazia tirada, o espaço no fim de uma linha do meio, o separador de linha do
    /// Unicode e o tab no lugar do espaço.
    /// </summary>
    [Theory]
    [InlineUsuarioUnicoAutoData("\n", " ")]
    [InlineUsuarioUnicoAutoData("\n\n", "\n")]
    [InlineUsuarioUnicoAutoData("\n", " \n")]
    [InlineUsuarioUnicoAutoData("\n", "\u2028")]
    [InlineUsuarioUnicoAutoData(" ", "\t")]
    public void ConfereResumo_Quando_LinhasAlteradas_Deve_NaoConferir(
        string trecho,
        string troca,
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento)
    {
        VinculoParaModelo vinculo = VinculoParaModelo.De(Vincular(despesa, transacoes, lancamento), despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false);

        vinculo.ConfereResumo(vinculo.Resumo!.Replace(trecho, troca, StringComparison.Ordinal)).Should().BeFalse();
    }

    [Fact]
    public void ConfereResumo_Quando_Falha_Deve_NaoConferir()
    {
        VinculoParaModelo.Falha(ErrosParaModelo.Vinculo.DespesaJaPaga).ConfereResumo(string.Empty).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void Serializar_Quando_CompraEmFaturaPaga_Deve_LevarADespesaPagaComOValorCobrado(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento)
    {
        TransacaoCartao compra = Cobrar(despesa, cartao, transacoes, lancamento);
        PagamentosFaturas pagamentosFaturas = cartao.MontarPagamentosFaturas(despesa.Parcelas[^1].MesReferencia);

        JsonObject json = VinculoParaModelo.De(compra, despesa, pagamentosFaturas, refazVinculoDesfeito: false).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("transacao", "despesa", "valorProjetado", "resumo");
        VinculoLido vinculo = new(json);
        vinculo.Despesa.Status.Should().Be(StatusPagamento.Pago.Name);
        vinculo.Despesa.Valor.Should().Be(compra.ValorAbsoluto);
    }

    [Theory, UsuarioUnicoAutoData]
    public void De_Quando_TransacaoNaoPagouADespesa_Deve_LancarExcecao(DespesaSimples despesa, TransacoesDeTeste transacoes, LancamentoConta lancamento)
    {
        Transacao transacao = transacoes.DaConta(lancamento.SemCategoria().ComoSaida());

        Action act = () => VinculoParaModelo.De(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), refazVinculoDesfeito: false);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("despesa");
    }

    private const string EspacoNaoSeparavel = " ";

    private static string ComEspacosComuns(string texto) => texto.Replace(EspacoNaoSeparavel, " ", StringComparison.Ordinal);

    /// <summary>A compra da última parcela da despesa, no cartão dela, vinculada à despesa: a parcela fica cobrada e pendente.</summary>
    private static TransacaoCartao Cobrar(DespesaParcelada despesa, Cartao cartao, TransacoesDeTeste transacoes, LancamentoConta lancamento) =>
        Cobrar(despesa, cartao, transacoes, lancamento, numeroParcela: despesa.Parcelas.Count);

    private static TransacaoCartao Cobrar(DespesaParcelada despesa, Cartao cartao, TransacoesDeTeste transacoes, LancamentoConta lancamento, int numeroParcela)
    {
        LancamentoCartao compra = LancamentoCartao.Criar(
            despesa.DataOcorrencia,
            hora: null,
            (decimal.Abs(lancamento.Valor) + 1m) * -1,
            despesa.Descricao,
            textoContraparte: null,
            (Parcela)(numeroParcela, despesa.Parcelas.Count),
            categoriaBanco: null,
            lancamento.Identidade);
        TransacaoCartao transacao = transacoes.DoCartao(cartao, compra);
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();
        return transacao;
    }

    /// <summary>O estorno integral da compra na mesma fatura, já conciliado com a despesa que ela cobrou.</summary>
    private static TransacaoCartao Estornar(TransacaoCartao compra, DespesaParcelada despesa, Cartao cartao, TransacoesDeTeste transacoes, LancamentoConta lancamento)
    {
        LancamentoCartao linha = LancamentoCartao.Criar(
            compra.Data,
            hora: null,
            compra.ValorAbsoluto,
            compra.Descricao,
            textoContraparte: null,
            parcela: null,
            categoriaBanco: null,
            lancamento.Identidade);
        TransacaoCartao estorno = transacoes.DoCartao(cartao, linha);
        ConciliacaoEstornosService.Conciliar(despesa.IdUsuario, [compra, estorno], [despesa]).ComCobranca.Should().ContainSingle();
        return estorno;
    }

    private static Transacao Vincular(DespesaSimples despesa, TransacoesDeTeste transacoes, LancamentoConta lancamento)
    {
        Transacao transacao = transacoes.DaConta(lancamento.SemCategoria().ComoSaida());
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();
        return transacao;
    }

    private sealed class UsuarioUnicoTextoSemDocumentoAutoDataAttribute : DomainAutoDataAttribute
    {
        public UsuarioUnicoTextoSemDocumentoAutoDataAttribute()
            : base(fixture => fixture.Customize(new CompositeCustomization(new UsuarioUnicoCustomization(), new TextoSemDocumentoCustomization())))
        {
        }
    }
}
