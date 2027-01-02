using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Importacoes.Eventos;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Cartoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class ImportacaoFactoryTests
{
    [Theory, DomainAutoData]
    public void Registrar_Quando_Conta_Deve_GuardarOsDadosDaImportacaoComOUsuarioEAConta(
        ContaBancaria conta,
        Periodo periodo,
        byte lidas,
        DateTimeOffset importadaEm)
    {
        ImportacaoExtrato result = ImportacaoFactory.Registrar(conta, periodo, lidas, importadaEm);

        result.IdUsuario.Should().Be(conta.IdUsuario);
        result.IdConta.Should().Be(conta.Id);
        result.Periodo.Should().Be(periodo);
        result.Lidas.Should().Be(lidas);
        result.ImportadaEm.Should().Be(importadaEm);
    }

    [Theory, DomainAutoData]
    public void Registrar_Quando_Cartao_Deve_GuardarOUsuarioOCartaoEOVencimentoDaFatura(
        Cartao cartao,
        Periodo periodo,
        VencimentoFatura vencimento,
        byte lidas,
        DateTimeOffset importadaEm)
    {
        ImportacaoFatura result = ImportacaoFactory
            .Registrar(cartao, cartoesUsuario: cartao.MontarCartoesUsuario(), importacoesFaturaMes: [], periodo, vencimento, lidas, pagamentosAnteriores: [], importadaEm)
            .Value;

        result.IdUsuario.Should().Be(cartao.IdUsuario);
        result.IdCartao.Should().Be(cartao.Id);
        result.Vencimento.Should().Be(vencimento);
        result.MesVencimento.Should().Be(vencimento.Mes);
    }

    [Theory, DomainAutoData]
    public void Registrar_Quando_PagamentoAnteriorNoPrincipal_Deve_GuardarOsPagamentos(
        Cartao cartao,
        Periodo periodo,
        VencimentoFatura vencimento,
        byte lidas,
        PagamentoFaturaAnterior pagamento,
        DateTimeOffset importadaEm)
    {
        cartao.MontarCartoesUsuario().AlterarPapel(cartao, PapelCartao.Principal);

        ImportacaoFatura result = ImportacaoFactory
            .Registrar(cartao, cartoesUsuario: cartao.MontarCartoesUsuario(), importacoesFaturaMes: [], periodo, vencimento, lidas, [pagamento], importadaEm)
            .Value;

        result.PagamentosAnteriores.Should().Equal(pagamento);
    }

    [Theory, DomainAutoData]
    public void Registrar_Quando_PagamentoAnteriorEmCartaoNaoPrincipal_Deve_LancarExcecao(
        Cartao cartao,
        Periodo periodo,
        VencimentoFatura vencimento,
        byte lidas,
        PagamentoFaturaAnterior pagamento,
        DateTimeOffset importadaEm)
    {
        cartao.MontarCartoesUsuario().AlterarPapel(cartao, PapelCartao.Adicional);

        Action registrar = () => ImportacaoFactory.Registrar(
            cartao,
            cartoesUsuario: cartao.MontarCartoesUsuario(),
            importacoesFaturaMes: [],
            periodo,
            vencimento,
            lidas,
            [pagamento],
            importadaEm);

        registrar.Should().ThrowExactly<ArgumentException>().WithParameterName("pagamentosAnteriores");
    }

    [Theory, DomainAutoData]
    public void Registrar_Quando_Cartao_Deve_RegistrarFaturaCartaoImportadaEvent(
        Cartao cartao,
        Periodo periodo,
        VencimentoFatura vencimento,
        byte lidas,
        DateTimeOffset importadaEm)
    {
        ImportacaoFatura result = ImportacaoFactory
            .Registrar(cartao, cartoesUsuario: cartao.MontarCartoesUsuario(), importacoesFaturaMes: [], periodo, vencimento, lidas, pagamentosAnteriores: [], importadaEm)
            .Value;

        result.Eventos.Should().Equal(new FaturaCartaoImportadaEvent(cartao.IdUsuario, result.Id, cartao.Id));
    }

    [Theory, DomainAutoData]
    public void Registrar_Quando_Conta_Deve_RegistrarExtratoContaImportadoEvent(
        ContaBancaria conta,
        Periodo periodo,
        byte lidas,
        DateTimeOffset importadaEm)
    {
        ImportacaoExtrato result = ImportacaoFactory.Registrar(conta, periodo, lidas, importadaEm);

        result.Eventos.Should().Equal(new ExtratoContaImportadoEvent(conta.IdUsuario, result.Id, conta.Id));
    }

    [Theory, DomainAutoData]
    public void Registrar_Quando_CartaoComLidasNegativas_Deve_LancarExcecao(
        Cartao cartao,
        Periodo periodo,
        VencimentoFatura vencimento,
        DateTimeOffset importadaEm)
    {
        Action registrar = () => ImportacaoFactory.Registrar(
            cartao,
            cartoesUsuario: cartao.MontarCartoesUsuario(),
            importacoesFaturaMes: [],
            periodo,
            vencimento,
            lidas: -1,
            pagamentosAnteriores: [],
            importadaEm);

        registrar.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("lidas");
    }

    [Theory, DomainAutoData]
    public void Registrar_Quando_LidasNegativas_Deve_LancarExcecao(
        ContaBancaria conta,
        Periodo periodo,
        DateTimeOffset importadaEm)
    {
        Action registrar = () => ImportacaoFactory.Registrar(conta, periodo, lidas: -1, importadaEm);

        registrar.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("lidas");
    }

    [Theory, VencimentoCicloCartaoAutoData]
    public void Registrar_Quando_FaturaJaImportadaComOutraDataNoMesmoMes_Deve_Falhar(
        [Frozen] MesReferencia mes,
        [Frozen] Cartao cartao,
        ImportacaoFatura importada,
        DiaVencimentoCartao outroDia)
    {
        Result<ImportacaoFatura, Erro> result = ImportacaoFactory.Registrar(
            cartao,
            cartoesUsuario: cartao.MontarCartoesUsuario(),
            [importada],
            importada.Periodo,
            VencimentoFatura.Projetado(mes, outroDia),
            importada.Lidas,
            pagamentosAnteriores: [],
            importada.ImportadaEm);

        result.Should().Fail().Which.Should().Be(ErroFaturaJaImportadaComOutroVencimento.Instancia);
    }

    [Theory, VencimentoCicloCartaoAutoData]
    public void ConferirVencimentoFatura_Quando_MesmoCartaoComOutraDataNoMesmoMes_Deve_Falhar(
        [Frozen] MesReferencia mes,
        [Frozen] Cartao cartao,
        ImportacaoFatura importada,
        DiaVencimentoCartao outroDia)
    {
        UnitResult<Erro> result = ImportacaoFactory.ConferirVencimentoFatura(
            cartao.IdUsuario,
            cartao.Banco,
            VencimentoFatura.Projetado(mes, outroDia),
            cartoesFatura: [cartao],
            cartoesUsuario: cartao.MontarCartoesUsuario(),
            [importada]);

        result.Should().Fail().Which.Should().Be(ErroFaturaJaImportadaComOutroVencimento.Instancia);
    }

    [Theory, VencimentoCicloCartaoAutoData]
    public void ConferirVencimentoFatura_Quando_OutroCartaoMesmaFaturaComOutraDataNoMesmoMes_Deve_Falhar(
        [Frozen] MesReferencia mes,
        [Frozen] Cartao cartao,
        ImportacaoFatura importada,
        SufixoCartao outroSufixo,
        DiaVencimentoCartao outroDia)
    {
        Cartao outroFinal = cartao.OutroFinal(outroSufixo);

        UnitResult<Erro> result = ImportacaoFactory.ConferirVencimentoFatura(
            cartao.IdUsuario,
            cartao.Banco,
            VencimentoFatura.Projetado(mes, outroDia),
            cartoesFatura: [outroFinal],
            cartoesUsuario: cartao.MontarCartoesUsuario(outroFinal),
            [importada]);

        result.Should().Fail().Which.Should().Be(ErroFaturaJaImportadaComOutroVencimento.Instancia);
    }

    [Theory, VencimentoCicloCartaoAutoData]
    public void ConferirVencimentoFatura_Quando_CartaoOutraFatura_Deve_Aceitar(
        [Frozen] MesReferencia mes,
        [Frozen] Cartao cartao,
        ImportacaoFatura importada,
        DiaVencimentoCartao outroDia)
    {
        Cartao cartaoOutroBanco = cartao.EmOutroBanco();

        UnitResult<Erro> result = ImportacaoFactory.ConferirVencimentoFatura(
            cartao.IdUsuario,
            cartaoOutroBanco.Banco,
            VencimentoFatura.Projetado(mes, outroDia),
            cartoesFatura: [cartaoOutroBanco],
            cartoesUsuario: cartao.MontarCartoesUsuario(cartaoOutroBanco),
            [importada]);

        result.Should().Succeed();
    }

    [Theory, VencimentoCicloCartaoAutoData]
    public void ConferirVencimentoFatura_Quando_MesmaData_Deve_Aceitar([Frozen] Cartao cartao, ImportacaoFatura importada)
    {
        UnitResult<Erro> result = ImportacaoFactory.ConferirVencimentoFatura(
            cartao.IdUsuario,
            cartao.Banco,
            importada.Vencimento,
            cartoesFatura: [cartao],
            cartoesUsuario: cartao.MontarCartoesUsuario(),
            [importada]);

        result.Should().Succeed();
    }

    [Theory, VencimentoCicloCartaoAutoData]
    public void ConferirVencimentoFatura_Quando_OutroMes_Deve_Aceitar(
        [Frozen] Cartao cartao,
        ImportacaoFatura importada,
        MesReferencia outroMes,
        DiaVencimentoCartao dia)
    {
        UnitResult<Erro> result = ImportacaoFactory.ConferirVencimentoFatura(
            cartao.IdUsuario,
            cartao.Banco,
            VencimentoFatura.Projetado(outroMes, dia),
            cartoesFatura: [cartao],
            cartoesUsuario: cartao.MontarCartoesUsuario(),
            [importada]);

        result.Should().Succeed();
    }

    [Theory, DomainAutoData]
    public void ConferirVencimentoFatura_Quando_SemImportacoes_Deve_Aceitar(Cartao cartao, VencimentoFatura vencimento)
    {
        UnitResult<Erro> result = ImportacaoFactory.ConferirVencimentoFatura(
            cartao.IdUsuario,
            cartao.Banco,
            vencimento,
            cartoesFatura: [cartao],
            cartoesUsuario: cartao.MontarCartoesUsuario(),
            importacoesFaturaMes: []);

        result.Should().Succeed();
    }

    [Theory, VencimentoCicloCartaoAutoData]
    public void ConferirVencimentoFatura_Quando_ImportacaoOutroUsuario_Deve_LancarExcecao(
        Cartao cartao,
        ImportacaoFatura importacaoOutroUsuario,
        VencimentoFatura vencimento)
    {
        Action conferir = () => ImportacaoFactory.ConferirVencimentoFatura(
            cartao.IdUsuario,
            cartao.Banco,
            vencimento,
            cartoesFatura: [cartao],
            cartoesUsuario: cartao.MontarCartoesUsuario(),
            [importacaoOutroUsuario]);

        conferir.Should().ThrowExactly<ArgumentException>().WithParameterName("importacoesFaturaMes");
    }

    [Theory, DomainAutoData]
    public void ConferirVencimentoFatura_Quando_CartaoUsuarioDeOutroUsuario_Deve_LancarExcecao(
        Cartao cartao,
        Cartao cartaoOutroUsuario,
        VencimentoFatura vencimento)
    {
        Action conferir = () => ImportacaoFactory.ConferirVencimentoFatura(
            cartao.IdUsuario,
            cartao.Banco,
            vencimento,
            cartoesFatura: [cartao],
            cartaoOutroUsuario.MontarCartoesUsuario(),
            importacoesFaturaMes: []);

        conferir.Should().ThrowExactly<ArgumentException>().WithParameterName("cartoesUsuario");
    }

    [Theory, DomainAutoData]
    public void ConferirVencimentoFatura_Quando_CartaoFaturaDeOutroUsuario_Deve_LancarExcecao(
        Cartao cartao,
        Cartao cartaoOutroUsuario,
        VencimentoFatura vencimento)
    {
        Action conferir = () => ImportacaoFactory.ConferirVencimentoFatura(
            cartao.IdUsuario,
            cartao.Banco,
            vencimento,
            [cartaoOutroUsuario],
            cartoesUsuario: cartao.MontarCartoesUsuario(),
            importacoesFaturaMes: []);

        conferir.Should().ThrowExactly<ArgumentException>().WithParameterName("cartoesFatura");
    }

    [Theory, DomainAutoData]
    public void Registrar_Deve_GerarIdVersao7(
        ContaBancaria conta,
        Periodo periodo,
        byte lidas,
        DateTimeOffset importadaEm)
    {
        ImportacaoExtrato result = ImportacaoFactory.Registrar(conta, periodo, lidas, importadaEm);

        result.Id.Value.Version.Should().Be(7);
    }
}
