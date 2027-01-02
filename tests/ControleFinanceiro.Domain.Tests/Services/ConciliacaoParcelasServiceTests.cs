using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Beneficiarios;
using ControleFinanceiro.Tests.Shared.Cartoes;
using ControleFinanceiro.Tests.Shared.Transacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class ConciliacaoParcelasServiceTests
{
    private const decimal ValorMenor = 100m;
    private const decimal ValorMaior = 200m;

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_ParcelaDaCompra_Deve_VincularSoOMesmoNumero(CompraDeTeste compra)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        TransacaoCartao transacao = compra.Transacao(compra.Parcela());

        ConciliacaoParcelas result = compra.Conciliar([despesa], [transacao]);

        DeveTerSeparado(result, vinculadas: [transacao], semParcela: []);
        despesa.Parcelas[2].Cobranca!.IdTransacao.Should().Be(transacao.Id);
        despesa.Parcelas.Where(p => p.NumeroParcela != 3).Should().OnlyContain(p => p.Cobranca == null);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_ParcelaSeguinteDaDespesaExistente_Deve_VincularNaMesmaDespesa(CompraDeTeste compra)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        TransacaoCartao terceira = compra.Transacao(compra.Parcela());
        compra.Conciliar([despesa], [terceira]);
        TransacaoCartao quarta = compra.Transacao(compra.Parcela(numero: 4));

        ConciliacaoParcelas result = compra.Conciliar([despesa], [terceira, quarta]);

        DeveTerSeparado(result, vinculadas: [quarta], semParcela: []);
        despesa.Parcelas[2].Cobranca!.IdTransacao.Should().Be(terceira.Id);
        despesa.Parcelas[3].Cobranca!.IdTransacao.Should().Be(quarta.Id);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_ParcelaNasceuPaga_Deve_CobrarComOValorDaTransacaoEContinuarPaga(CompraDeTeste compra)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        Pagamento pagamento = despesa.Parcelas[0].Pagamento;
        TransacaoCartao transacao = compra.Transacao(compra.Parcela(numero: 1, valor: -ValorMaior));

        ConciliacaoParcelas result = compra.Conciliar([despesa], [transacao]);

        result.Vinculadas.Should().Equal(transacao);
        despesa.Parcelas[0].Cobranca.Should().Be(new Cobranca(transacao.Id, (ReaisNaoNegativo)ValorMaior));
        despesa.Parcelas[0].Pagamento.Should().Be(pagamento);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_GemeasDeMesmoValor_Deve_UsarTransacoesDistintas(CompraDeTeste compra)
    {
        IReadOnlyList<DespesaParcelada> gemeas = compra.Despesas(compra.Parcela(), compra.Parcela());
        TransacaoCartao primeira = compra.Transacao(compra.Parcela());
        TransacaoCartao segunda = compra.Transacao(compra.Parcela());

        ConciliacaoParcelas result = compra.Conciliar(gemeas, [primeira, segunda]);

        DeveTerSeparado(result, vinculadas: [primeira, segunda], semParcela: []);
        gemeas.Select(d => d.Parcelas[2].Cobranca?.IdTransacao).Should().BeEquivalentTo([primeira.Id, segunda.Id]);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_GemeasDeValoresDiferentes_Deve_CasarPeloValorNosDoisMeses(CompraDeTeste compra)
    {
        (DespesaParcelada menor, DespesaParcelada maior) = compra.GemeasDeValoresDiferentes();
        TransacaoCartao terceiraMaior = compra.Transacao(compra.Parcela(valor: -ValorMaior));
        TransacaoCartao terceiraMenor = compra.Transacao(compra.Parcela(valor: -ValorMenor));
        TransacaoCartao quartaMaior = compra.Transacao(compra.Parcela(numero: 4, valor: -ValorMaior));
        TransacaoCartao quartaMenor = compra.Transacao(compra.Parcela(numero: 4, valor: -ValorMenor));

        compra.Conciliar([menor, maior], [terceiraMaior, terceiraMenor, quartaMaior, quartaMenor]);

        menor.Parcelas[2].Cobranca!.IdTransacao.Should().Be(terceiraMenor.Id);
        menor.Parcelas[3].Cobranca!.IdTransacao.Should().Be(quartaMenor.Id);
        maior.Parcelas[2].Cobranca!.IdTransacao.Should().Be(terceiraMaior.Id);
        maior.Parcelas[3].Cobranca!.IdTransacao.Should().Be(quartaMaior.Id);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_GemeasDeMesmoValor_Deve_DesempatarPeloIdEmQualquerOrdemDasListas(CompraDeTeste compra)
    {
        DespesaParcelada[] gemeas = compra.Despesas(compra.Parcela(), compra.Parcela()).Order().ToArray();
        TransacaoCartao[] transacoes = new[] { compra.Transacao(compra.Parcela()), compra.Transacao(compra.Parcela()) }.Order().ToArray();

        compra.Conciliar(gemeas.Reverse().ToArray(), transacoes.Reverse().ToArray());

        gemeas[0].Parcelas[2].Cobranca!.IdTransacao.Should().Be(transacoes[0].Id);
        gemeas[1].Parcelas[2].Cobranca!.IdTransacao.Should().Be(transacoes[1].Id);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_GemeasDeMesmoValorETextosDiferentes_Deve_CasarPeloTexto(CompraDeTeste compra, TextoObrigatorio outroTexto)
    {
        DespesaParcelada[] gemeas = compra.GemeasDeTextosDiferentes(outroTexto);
        TransacaoCartao[] transacoes = compra.TransacoesMesmosTextosEmOrdemInversa(gemeas);

        compra.Conciliar(gemeas, transacoes);

        gemeas[0].Parcelas[2].Cobranca!.IdTransacao.Should().Be(transacoes[0].Id);
        gemeas[1].Parcelas[2].Cobranca!.IdTransacao.Should().Be(transacoes[1].Id);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_GemeasDeMesmoValorETextosDiferentesEmListasInvertidas_Deve_CasarPeloTexto(CompraDeTeste compra, TextoObrigatorio outroTexto)
    {
        DespesaParcelada[] gemeas = compra.GemeasDeTextosDiferentes(outroTexto);
        TransacaoCartao[] transacoes = compra.TransacoesMesmosTextosEmOrdemInversa(gemeas);

        compra.Conciliar(gemeas.Reverse().ToArray(), transacoes.Reverse().ToArray());

        gemeas[0].Parcelas[2].Cobranca!.IdTransacao.Should().Be(transacoes[0].Id);
        gemeas[1].Parcelas[2].Cobranca!.IdTransacao.Should().Be(transacoes[1].Id);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_SoATransacaoDoValorMaior_Deve_CasarPeloValorENaoPelaOrdem(CompraDeTeste compra)
    {
        (DespesaParcelada menor, DespesaParcelada maior) = compra.GemeasDeValoresDiferentes();
        TransacaoCartao transacao = compra.Transacao(compra.Parcela(valor: -ValorMaior));

        compra.Conciliar([menor, maior], [transacao]);

        maior.Parcelas[2].Cobranca!.IdTransacao.Should().Be(transacao.Id);
        menor.Parcelas[2].Cobranca.Should().BeNull();
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_UmaTemValorIgualEOutraNao_Deve_CasarOValorIgualEDepoisOQueSobrou(CompraDeTeste compra)
    {
        (DespesaParcelada menor, DespesaParcelada maior) = compra.GemeasDeValoresDiferentes();
        TransacaoCartao valorIgual = compra.Transacao(compra.Parcela(valor: -ValorMaior));
        TransacaoCartao semValorIgual = compra.Transacao(compra.Parcela(valor: (ValorMaior + 50m) * -1));

        compra.Conciliar([menor, maior], [valorIgual, semValorIgual]);

        maior.Parcelas[2].Cobranca!.IdTransacao.Should().Be(valorIgual.Id);
        menor.Parcelas[2].Cobranca!.IdTransacao.Should().Be(semValorIgual.Id);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_GemeasSemValorIgual_Deve_CasarNaOrdemDeValor(CompraDeTeste compra)
    {
        (DespesaParcelada menor, DespesaParcelada maior) = compra.GemeasDeValoresDiferentes();
        (TransacaoCartao transacaoMenor, TransacaoCartao transacaoMaior) = compra.TransacoesSemValorProjetado();

        compra.Conciliar([menor, maior], [transacaoMenor, transacaoMaior]);

        menor.Parcelas[2].Cobranca!.IdTransacao.Should().Be(transacaoMenor.Id);
        maior.Parcelas[2].Cobranca!.IdTransacao.Should().Be(transacaoMaior.Id);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_GemeasSemValorIgualEmListasInvertidas_Deve_CasarNaOrdemDeValor(CompraDeTeste compra)
    {
        (DespesaParcelada menor, DespesaParcelada maior) = compra.GemeasDeValoresDiferentes();
        (TransacaoCartao transacaoMenor, TransacaoCartao transacaoMaior) = compra.TransacoesSemValorProjetado();

        compra.Conciliar([maior, menor], [transacaoMaior, transacaoMenor]);

        menor.Parcelas[2].Cobranca!.IdTransacao.Should().Be(transacaoMenor.Id);
        maior.Parcelas[2].Cobranca!.IdTransacao.Should().Be(transacaoMaior.Id);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_ChamadaDeNovo_Deve_NaoVincularNemMudarNada(CompraDeTeste compra)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        TransacaoCartao transacao = compra.Transacao(compra.Parcela());
        compra.Conciliar([despesa], [transacao]);
        Cobranca?[] cobrancas = despesa.Parcelas.Select(p => p.Cobranca).ToArray();

        ConciliacaoParcelas result = compra.Conciliar([despesa], [transacao]);

        DeveTerSeparado(result, vinculadas: [], semParcela: []);
        despesa.Parcelas.Select(p => p.Cobranca).Should().Equal(cobrancas);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_VinculoExistente_Deve_PreservarEUsarATransacaoLivreNaOutraGemea(CompraDeTeste compra)
    {
        IReadOnlyList<DespesaParcelada> gemeas = compra.Despesas(compra.Parcela(), compra.Parcela());
        TransacaoCartao vinculada = compra.Transacao(compra.Parcela());
        TransacaoCartao livre = compra.Transacao(compra.Parcela());
        VinculoTransacaoService.Vincular(vinculada, gemeas[1], despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(gemeas[1].IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(gemeas[1].IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(gemeas[1].IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(gemeas[1].IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();

        ConciliacaoParcelas result = compra.Conciliar(gemeas, [vinculada, livre]);

        DeveTerSeparado(result, vinculadas: [livre], semParcela: []);
        gemeas[1].Parcelas[2].Cobranca!.IdTransacao.Should().Be(vinculada.Id);
        gemeas[0].Parcelas[2].Cobranca!.IdTransacao.Should().Be(livre.Id);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_VinculoFoiDesfeito_Deve_NaoRefazerEDeixarSemParcela(CompraDeTeste compra)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        TransacaoCartao transacao = compra.Transacao(compra.Parcela());
        compra.Conciliar([despesa], [transacao]);
        VinculoTransacaoService
            .DesfazerVinculo(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []))
            .Should().Succeed();

        ConciliacaoParcelas result = compra.Conciliar([despesa], [transacao]);

        DeveTerSeparado(result, vinculadas: [], semParcela: [transacao]);
        despesa.TransacoesCobranca.Should().BeEmpty();
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_VinculoFoiDesfeitoNumaGemea_Deve_VincularNaOutra(CompraDeTeste compra)
    {
        DespesaParcelada[] gemeas = compra.Despesas(compra.Parcela(), compra.Parcela()).Order().ToArray();
        TransacaoCartao transacao = compra.Transacao(compra.Parcela());
        compra.Conciliar(gemeas, [transacao]);
        VinculoTransacaoService
            .DesfazerVinculo(transacao, gemeas[0], new PagamentosFaturas(gemeas[0].IdUsuario, pagamentos: []))
            .Should().Succeed();

        ConciliacaoParcelas result = compra.Conciliar(gemeas, [transacao]);

        DeveTerSeparado(result, vinculadas: [transacao], semParcela: []);
        gemeas[0].TransacoesCobranca.Should().BeEmpty();
        gemeas[1].Parcelas[2].Cobranca!.IdTransacao.Should().Be(transacao.Id);
    }

    // Com o acréscimo, nenhuma transação tem o valor projetado, e o par sai da rodada por ordem de valor.
    [Theory]
    [InlineUsuarioUnicoAutoData(0.00)]
    [InlineUsuarioUnicoAutoData(1.00)]
    public void Conciliar_Quando_OsDoisVinculosDasGemeasForamDesfeitos_Deve_TrocarOsPares(decimal acrescimo, CompraDeTeste compra)
    {
        DespesaParcelada[] gemeas = compra.Despesas(compra.Parcela(), compra.Parcela()).Order().ToArray();
        LancamentoCartao lancamento = compra.Parcela(valor: (ValorMenor + acrescimo) * -1);
        TransacaoCartao[] transacoes = new[] { compra.Transacao(lancamento), compra.Transacao(lancamento) }.Order().ToArray();
        compra.Conciliar(gemeas, transacoes);
        VinculoTransacaoService
            .DesfazerVinculo(transacoes[0], gemeas[0], new PagamentosFaturas(gemeas[0].IdUsuario, pagamentos: []))
            .Should().Succeed();
        VinculoTransacaoService
            .DesfazerVinculo(transacoes[1], gemeas[1], new PagamentosFaturas(gemeas[1].IdUsuario, pagamentos: []))
            .Should().Succeed();

        ConciliacaoParcelas result = compra.Conciliar(gemeas, transacoes);

        DeveTerSeparado(result, vinculadas: transacoes, semParcela: []);
        gemeas[0].Parcelas[2].Cobranca!.IdTransacao.Should().Be(transacoes[1].Id);
        gemeas[1].Parcelas[2].Cobranca!.IdTransacao.Should().Be(transacoes[0].Id);
    }

    // Com o acréscimo, nenhuma transação tem o valor projetado, e o par sai da rodada por ordem de valor.
    [Theory]
    [InlineUsuarioUnicoAutoData(0.00)]
    [InlineUsuarioUnicoAutoData(1.00)]
    public void Conciliar_Quando_OsDoisVinculosDasGemeasForamDesfeitosEmListasInvertidas_Deve_TrocarOsPares(decimal acrescimo, CompraDeTeste compra)
    {
        DespesaParcelada[] gemeas = compra.Despesas(compra.Parcela(), compra.Parcela()).Order().ToArray();
        LancamentoCartao lancamento = compra.Parcela(valor: (ValorMenor + acrescimo) * -1);
        TransacaoCartao[] transacoes = new[] { compra.Transacao(lancamento), compra.Transacao(lancamento) }.Order().ToArray();
        compra.Conciliar(gemeas, transacoes);
        VinculoTransacaoService
            .DesfazerVinculo(transacoes[0], gemeas[0], new PagamentosFaturas(gemeas[0].IdUsuario, pagamentos: []))
            .Should().Succeed();
        VinculoTransacaoService
            .DesfazerVinculo(transacoes[1], gemeas[1], new PagamentosFaturas(gemeas[1].IdUsuario, pagamentos: []))
            .Should().Succeed();

        ConciliacaoParcelas result = compra.Conciliar(gemeas.Reverse().ToArray(), transacoes.Reverse().ToArray());

        DeveTerSeparado(result, vinculadas: transacoes, semParcela: []);
        gemeas[0].Parcelas[2].Cobranca!.IdTransacao.Should().Be(transacoes[1].Id);
        gemeas[1].Parcelas[2].Cobranca!.IdTransacao.Should().Be(transacoes[0].Id);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_TransacaoAMais_Deve_DeixarSemParcela(CompraDeTeste compra)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        TransacaoCartao[] transacoes = [compra.Transacao(compra.Parcela()), compra.Transacao(compra.Parcela())];

        ConciliacaoParcelas result = compra.Conciliar([despesa], transacoes);

        result.Vinculadas.Should().ContainSingle();
        result.SemParcela.Should().Equal(transacoes.Except(result.Vinculadas));
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_OutraData_Deve_DeixarSemParcela(CompraDeTeste compra)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        TransacaoCartao transacao = compra.Transacao(compra.Parcela(data: despesa.DataOcorrencia.AddDays(1)));

        ConciliacaoParcelas result = compra.Conciliar([despesa], [transacao]);

        DeveTerSeparado(result, vinculadas: [], semParcela: [transacao]);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_OutroTextoDoMesmoBeneficiario_Deve_VincularNaMesmaDespesa(CompraDeTeste compra, TextoObrigatorio outroTexto)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        compra.AtribuirAliasBeneficiarioCompra(outroTexto);
        TransacaoCartao transacao = compra.Transacao(compra.Parcela(descricao: outroTexto));

        ConciliacaoParcelas result = compra.Conciliar([despesa], [transacao]);

        DeveTerSeparado(result, vinculadas: [transacao], semParcela: []);
        despesa.Parcelas[2].Cobranca!.IdTransacao.Should().Be(transacao.Id);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_TextoSemAlias_Deve_DeixarSemParcela(CompraDeTeste compra, TextoObrigatorio textoSemAlias)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        TransacaoCartao transacao = compra.Transacao(compra.Parcela(descricao: textoSemAlias));

        ConciliacaoParcelas result = compra.Conciliar([despesa], [transacao]);

        DeveTerSeparado(result, vinculadas: [], semParcela: [transacao]);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_OutroBeneficiario_Deve_DeixarSemParcela(CompraDeTeste compra, TextoObrigatorio textoOutroBeneficiario)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        compra.CriarBeneficiario(textoOutroBeneficiario);
        TransacaoCartao transacao = compra.Transacao(compra.Parcela(descricao: textoOutroBeneficiario));

        ConciliacaoParcelas result = compra.Conciliar([despesa], [transacao]);

        DeveTerSeparado(result, vinculadas: [], semParcela: [transacao]);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_OutroTotal_Deve_DeixarSemParcela(CompraDeTeste compra)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        TransacaoCartao transacao = compra.Transacao(compra.Parcela(total: 12));

        ConciliacaoParcelas result = compra.Conciliar([despesa], [transacao]);

        DeveTerSeparado(result, vinculadas: [], semParcela: [transacao]);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_OutroCartao_Deve_DeixarSemParcela(CompraDeTeste compra, Cartao outroCartao, TransacoesDeTeste transacoes)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        TransacaoCartao transacao = transacoes.DoCartao(outroCartao, compra.Parcela());

        ConciliacaoParcelas result = compra.Conciliar([despesa], [transacao]);

        DeveTerSeparado(result, vinculadas: [], semParcela: [transacao]);
    }

    [Theory]
    [InlineUsuarioUnicoAutoData("loja de exemplo")]
    [InlineUsuarioUnicoAutoData("LÓJA DE EXEMPLO")]
    [InlineUsuarioUnicoAutoData("  LOJA   DE  EXEMPLO ")]
    public void Conciliar_Quando_DescricaoDifereNaForma_Deve_ReconhecerAMesmaCompra(string descricao, CompraDeTeste compra)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela(descricao: (TextoObrigatorio)"LOJA DE EXEMPLO")).Single();
        TransacaoCartao transacao = compra.Transacao(compra.Parcela(descricao: (TextoObrigatorio)descricao));

        ConciliacaoParcelas result = compra.Conciliar([despesa], [transacao]);

        result.Vinculadas.Should().Equal(transacao);
    }

    [Theory]
    [InlineUsuarioUnicoAutoData(50.00)]
    [InlineUsuarioUnicoAutoData(0.00)]
    public void Conciliar_Quando_TransacaoNaoEhSaida_Deve_Ignorar(decimal valor, CompraDeTeste compra)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        TransacaoCartao transacao = compra.Transacao(compra.Parcela(valor: valor));

        ConciliacaoParcelas result = compra.Conciliar([despesa], [transacao]);

        DeveTerSeparado(result, vinculadas: [], semParcela: []);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Conciliar_Quando_TransacaoAVista_Deve_Ignorar(CompraDeTeste compra, VinculoTransacaoServiceTests.SaidaDeTeste saida)
    {
        DespesaParcelada despesa = compra.Despesas(compra.Parcela()).Single();
        TransacaoCartao transacao = compra.Transacao(saida.AVista());

        ConciliacaoParcelas result = compra.Conciliar([despesa], [transacao]);

        DeveTerSeparado(result, vinculadas: [], semParcela: []);
    }

    [Theory, DomainAutoData]
    public void Conciliar_Quando_DespesaDeOutroUsuario_Deve_LancarExcecao(DespesaParcelada deOutroUsuario, IdUsuario idUsuario)
    {
        Action act = () => ConciliacaoParcelasService.Conciliar(idUsuario, new BeneficiariosUsuario(idUsuario, beneficiarios: []), [deOutroUsuario], transacoesParceladas: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("parceladas");
    }

    [Theory, DomainAutoData]
    public void Conciliar_Quando_BeneficiarioDeOutroUsuario_Deve_LancarExcecao(Beneficiario deOutroUsuario, IdUsuario idUsuario)
    {
        Action act = () => ConciliacaoParcelasService.Conciliar(idUsuario, deOutroUsuario.MontarBeneficiariosUsuario(), parceladas: [], transacoesParceladas: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("beneficiarios");
    }

    // O id vem antes do [Frozen]: só o que é pedido depois dele sai do usuário congelado.
    [Theory, DomainAutoData]
    public void Conciliar_Quando_TransacaoDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, [Frozen] IdUsuario outroUsuario, CompraDeTeste compra)
    {
        TransacaoCartao deOutroUsuario = compra.Transacao(compra.Parcela());
        deOutroUsuario.IdUsuario.Should().Be(outroUsuario);

        Action act = () => ConciliacaoParcelasService.Conciliar(idUsuario, new BeneficiariosUsuario(idUsuario, beneficiarios: []), parceladas: [], [deOutroUsuario]);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transacoesParceladas");
    }

    [Theory, DomainAutoData]
    public void Conciliar_Quando_ListasVazias_Deve_RetornarListasVazias(IdUsuario idUsuario)
    {
        ConciliacaoParcelas result = ConciliacaoParcelasService.Conciliar(
            idUsuario,
            new BeneficiariosUsuario(idUsuario, beneficiarios: []),
            parceladas: [],
            transacoesParceladas: []);

        DeveTerSeparado(result, vinculadas: [], semParcela: []);
    }

    private static void DeveTerSeparado(ConciliacaoParcelas conciliacao, TransacaoCartao[] vinculadas, TransacaoCartao[] semParcela)
    {
        conciliacao.Vinculadas.Should().BeEquivalentTo(vinculadas);
        conciliacao.SemParcela.Should().BeEquivalentTo(semParcela);
    }

    /// <summary>
    /// Uma compra num cartão, com os lançamentos, as despesas e as transações que os testes derivam dela, e os
    /// beneficiários do usuário, que os textos das despesas criadas ganham e que a conciliação recebe.
    /// </summary>
    public sealed class CompraDeTeste
    {
        private readonly BeneficiariosUsuario _beneficiarios;
        private readonly Cartao _cartao;
        private readonly TransacoesDeTeste _transacoes;
        private readonly DateOnly _data;
        private readonly TextoObrigatorio _descricao;
        private readonly IdentidadeLancamento _identidade;

        public CompraDeTeste(Cartao cartao, TransacoesDeTeste transacoes, DateOnly data, TextoObrigatorio descricao, IdentidadeLancamento identidade)
        {
            _beneficiarios = new(cartao.IdUsuario, beneficiarios: []);
            _cartao = cartao;
            _transacoes = transacoes;
            _data = data;
            _descricao = descricao;
            _identidade = identidade;
        }

        /// <summary>Por padrão, a parcela 3 de 10: a despesa criada dela tem parcelas pagas antes e pendentes depois.</summary>
        public LancamentoCartao Parcela(int numero = 3, int total = 10, decimal valor = -ValorMenor, DateOnly? data = null, TextoObrigatorio? descricao = null)
        {
            return LancamentoCartao.Criar(
                data ?? _data,
                hora: null,
                valor,
                descricao ?? _descricao,
                textoContraparte: null,
                (Parcela)(numero, total),
                categoriaBanco: null,
                _identidade);
        }

        /// <summary>
        /// Uma despesa por lançamento: repetir a mesma chave cria compras gêmeas. O texto ainda sem beneficiário ganha um.
        /// </summary>
        public IReadOnlyList<DespesaParcelada> Despesas(params LancamentoCartao[] lancamentos)
        {
            BeneficiariosResolvidos.Resolver(_beneficiarios, lancamentos);
            VencimentoFatura vencimento = _cartao.ObterVencimentoNoMes(lancamentos[0].PrimeiroMesVencimentoPossivel.Posterior());

            return DespesaParceladaFactory.CriarDaFatura(
                _cartao.IdUsuario,
                _beneficiarios,
                new CategoriasUsuario(_cartao.IdUsuario, categorias: []),
                _cartao,
                _cartao.FaturaCom(vencimento, lancamentos),
                parceladasDoUsuario: []);
        }

        /// <summary>
        /// A de maior valor tem sempre o menor id, para a ordem por id não imitar a ordem por valor. O id do mesmo
        /// milissegundo é aleatório, então as gêmeas são recriadas até ele sair assim.
        /// </summary>
        public (DespesaParcelada Menor, DespesaParcelada Maior) GemeasDeValoresDiferentes()
        {
            IReadOnlyList<DespesaParcelada> gemeas;
            do
                gemeas = Despesas(Parcela(valor: -ValorMaior), Parcela(valor: -ValorMenor));
            while (gemeas[0].CompareTo(gemeas[1]) > 0);

            return (Menor: gemeas[1], Maior: gemeas[0]);
        }

        /// <summary>
        /// Duas gêmeas de mesmo valor, na ordem do id, uma com o texto da compra e a outra com o
        /// <paramref name="outroTexto"/>, também alias do beneficiário.
        /// </summary>
        public DespesaParcelada[] GemeasDeTextosDiferentes(TextoObrigatorio outroTexto)
        {
            CriarBeneficiario(_descricao);
            AtribuirAliasBeneficiarioCompra(outroTexto);

            return Despesas(Parcela(), Parcela(descricao: outroTexto)).Order().ToArray();
        }

        /// <summary>
        /// Uma transação com o texto de cada uma das <paramref name="gemeas"/>, na mesma posição. A da primeira tem sempre o
        /// maior id, para o desempate pelo id não imitar o texto.
        /// </summary>
        /// <param name="gemeas">As <see cref="GemeasDeTextosDiferentes"/>, na ordem do id.</param>
        public TransacaoCartao[] TransacoesMesmosTextosEmOrdemInversa(IReadOnlyList<DespesaParcelada> gemeas)
        {
            TransacaoCartao[] transacoes;
            do
                transacoes = gemeas.Select(d => Transacao(Parcela(descricao: d.Descricao))).ToArray();
            while (transacoes[0].CompareTo(transacoes[1]) < 0);

            return transacoes;
        }

        /// <summary>
        /// Uma transação um pouco acima do valor de cada uma das <see cref="GemeasDeValoresDiferentes"/>. A de maior valor
        /// também tem sempre o menor id.
        /// </summary>
        public (TransacaoCartao Menor, TransacaoCartao Maior) TransacoesSemValorProjetado()
        {
            TransacaoCartao maior;
            TransacaoCartao menor;
            do
            {
                maior = Transacao(Parcela(valor: (ValorMaior + 1m) * -1));
                menor = Transacao(Parcela(valor: (ValorMenor + 1m) * -1));
            }
            while (maior.CompareTo(menor) > 0);

            return (Menor: menor, Maior: maior);
        }

        /// <summary>Cadastra o texto como outro alias do beneficiário da compra, como o banco que muda o texto entre faturas.</summary>
        public void AtribuirAliasBeneficiarioCompra(TextoObrigatorio texto)
        {
            Beneficiario beneficiarioCompra = _beneficiarios.Single(b => b.PossuiAlias((Alias)_descricao.ToString()));

            BeneficiariosResolvidos.AtribuirAlias(_beneficiarios, beneficiarioCompra, texto.ToString());
        }

        /// <summary>Cadastra um beneficiário só do texto, sem despesa.</summary>
        public void CriarBeneficiario(TextoObrigatorio texto) =>
            BeneficiariosResolvidos.Resolver(_beneficiarios, [Parcela(descricao: texto)]);

        public TransacaoCartao Transacao(LancamentoCartao lancamento) => _transacoes.DoCartao(_cartao, lancamento);

        public ConciliacaoParcelas Conciliar(IReadOnlyCollection<DespesaParcelada> despesas, IReadOnlyCollection<TransacaoCartao> transacoes) =>
            ConciliacaoParcelasService.Conciliar(_cartao.IdUsuario, _beneficiarios, despesas, transacoes);
    }
}
