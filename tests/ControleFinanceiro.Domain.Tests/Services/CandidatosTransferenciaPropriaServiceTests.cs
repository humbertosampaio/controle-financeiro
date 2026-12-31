using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class CandidatosTransferenciaPropriaServiceTests
{
    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_ParUnicoComNomeNasDuasPontas_Deve_ApontarOParConclusivo(CenarioTransferencia cenario, LancamentoConta linha)
    {
        LancamentoConta linhaComNome = cenario.Nomear(linha);
        TransacaoConta saida = cenario.Enviar(linhaComNome);
        TransacaoConta entrada = cenario.Receber(linhaComNome);

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        CandidatoTransferenciaPropria candidato = result.Should().ContainSingle().Which;
        candidato.Par.IdSaida.Should().Be(saida.Id);
        candidato.Par.IdEntrada.Should().Be(entrada.Id);
        candidato.EhParUnico.Should().BeTrue();
        candidato.SaidaMencionaUsuario.Should().BeTrue();
        candidato.EntradaMencionaUsuario.Should().BeTrue();
        candidato.TemMesmaData.Should().BeTrue();
        candidato.EhConclusivo.Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_NomeApenasNaContraparteDaSaida_Deve_ApontarOParConclusivo(CenarioTransferencia cenario, LancamentoConta linha)
    {
        cenario.Enviar(cenario.NomearContraparte(linha));
        cenario.Receber(linha);

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        CandidatoTransferenciaPropria candidato = result.Should().ContainSingle().Which;
        candidato.SaidaMencionaUsuario.Should().BeTrue();
        candidato.EhConclusivo.Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_NomeNasDuasPontasEmDatasDiferentes_Deve_ApontarOParConclusivo(CenarioTransferencia cenario, LancamentoConta linha)
    {
        LancamentoConta linhaComNome = cenario.Nomear(linha);
        cenario.Enviar(linhaComNome);
        cenario.Receber(linhaComNome, diasDepois: 1);

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        CandidatoTransferenciaPropria candidato = result.Should().ContainSingle().Which;
        candidato.EntradaMencionaUsuario.Should().BeTrue();
        candidato.TemMesmaData.Should().BeFalse();
        candidato.EhConclusivo.Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_NomeApenasNaSaidaNaMesmaData_Deve_ApontarOParConclusivo(CenarioTransferencia cenario, LancamentoConta linha)
    {
        cenario.Enviar(cenario.Nomear(linha));
        cenario.Receber(linha);

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        CandidatoTransferenciaPropria candidato = result.Should().ContainSingle().Which;
        candidato.EntradaMencionaUsuario.Should().BeFalse();
        candidato.TemMesmaData.Should().BeTrue();
        candidato.EhConclusivo.Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_NomeApenasNaSaidaEmDatasDiferentes_Deve_ApontarOParNaoConclusivo(CenarioTransferencia cenario, LancamentoConta linha)
    {
        cenario.Enviar(cenario.Nomear(linha));
        cenario.Receber(linha, diasDepois: 1);

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        CandidatoTransferenciaPropria candidato = result.Should().ContainSingle().Which;
        candidato.EhParUnico.Should().BeTrue();
        candidato.SaidaMencionaUsuario.Should().BeTrue();
        candidato.EhConclusivo.Should().BeFalse();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_NomeApenasNaEntrada_Deve_ApontarOParNaoConclusivo(CenarioTransferencia cenario, LancamentoConta linha)
    {
        cenario.Enviar(linha);
        cenario.Receber(cenario.Nomear(linha));

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        CandidatoTransferenciaPropria candidato = result.Should().ContainSingle().Which;
        candidato.EhParUnico.Should().BeTrue();
        candidato.SaidaMencionaUsuario.Should().BeFalse();
        candidato.EntradaMencionaUsuario.Should().BeTrue();
        candidato.EhConclusivo.Should().BeFalse();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_DuasEntradasParaASaida_Deve_ApontarOsDoisParesComoEmpate(CenarioTransferencia cenario, LancamentoConta linha)
    {
        LancamentoConta linhaComNome = cenario.Nomear(linha);
        cenario.Enviar(linhaComNome);
        TransacaoConta entrada = cenario.Receber(linhaComNome);
        TransacaoConta outraEntrada = cenario.Receber(linhaComNome);

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        result.Select(c => c.Par.IdEntrada).Should().Equal(entrada.Id, outraEntrada.Id);
        result.Should().OnlyContain(c => !c.EhParUnico && c.SaidaMencionaUsuario && !c.EhConclusivo);
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_DuasSaidasParaAEntrada_Deve_ApontarOsDoisParesComoEmpate(CenarioTransferencia cenario, LancamentoConta linha)
    {
        LancamentoConta linhaComNome = cenario.Nomear(linha);
        TransacaoConta saida = cenario.Enviar(linhaComNome);
        TransacaoConta outraSaida = cenario.Enviar(linhaComNome);
        cenario.Receber(linhaComNome);

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        result.Select(c => c.Par.IdSaida).Should().Equal(saida.Id, outraSaida.Id);
        result.Should().OnlyContain(c => !c.EhParUnico && c.SaidaMencionaUsuario && !c.EhConclusivo);
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_SaidaSemEntradaDeMesmoValor_Deve_FicarSemCandidato(CenarioTransferencia cenario, LancamentoConta linha)
    {
        LancamentoConta linhaComNome = cenario.Nomear(linha);
        decimal valorComUmCentavoAMais = decimal.Abs(linha.Valor) + 0.01m;
        cenario.Enviar(linhaComNome);
        cenario.Receber(linhaComNome.NaContaComValor(linha.Data, valorComUmCentavoAMais));

        cenario.Apontar().Should().BeEmpty();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_SaidaJaPagouUmaSimples_Deve_FicarSemCandidato(
        CenarioTransferencia cenario,
        DespesaSimples simples,
        LancamentoConta linha)
    {
        LancamentoConta linhaComNome = cenario.Nomear(linha);
        TransacaoConta saida = cenario.Enviar(linhaComNome);
        cenario.Receber(linhaComNome);
        Vincular(saida, simples, new CartoesUsuario(simples.IdUsuario, cartoes: []));

        cenario.Apontar(simples).Should().BeEmpty();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_SaidaJaPagouUmaFatura_Deve_FicarSemCandidato(
        [Frozen] Cartao cartao,
        CenarioTransferencia cenario,
        TransacoesDeTeste transacoes,
        DespesaAdiada adiada,
        LancamentoConta linha)
    {
        LancamentoConta linhaComNome = cenario.Nomear(linha);
        TransacaoConta saida = cenario.Enviar(linhaComNome);
        cenario.Receber(linhaComNome);
        CartoesUsuario cartoesUsuario = cartao.MontarCartoesUsuario();
        Vincular(transacoes.DoCartao(cartao, linha.SemCategoria().ComoSaida()), adiada, cartoesUsuario);
        PagamentoFaturaService
            .Pagar(saida, cartao, adiada.MesReferencia, cartoesUsuario, [adiada], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []))
            .Should()
            .Succeed();

        cenario.Apontar(adiada).Should().BeEmpty();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_SaidaPagouFaturaSemDespesaPaga_Deve_FicarSemCandidato(
        CenarioTransferencia cenario,
        Cartao cartao,
        MesReferencia mesVencimento,
        LancamentoConta linha)
    {
        LancamentoConta linhaComNome = cenario.Nomear(linha);
        TransacaoConta saida = cenario.Enviar(linhaComNome);
        cenario.Receber(linhaComNome);

        cenario.Apontar(cartao.MontarPagamentosFaturas(mesVencimento, saida.Id, saida.Data)).Should().BeEmpty();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_SaidaEmTransferenciaVigente_Deve_FicarSemCandidato(CenarioTransferencia cenario, LancamentoConta linha)
    {
        cenario.Transferir(linha);
        cenario.Receber(linha);

        cenario.Apontar().Should().BeEmpty();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_EntradaEmTransferenciaVigente_Deve_FicarSemCandidato(CenarioTransferencia cenario, LancamentoConta linha)
    {
        cenario.Transferir(linha);
        cenario.Enviar(linha);

        cenario.Apontar().Should().BeEmpty();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_ParDesfeito_Deve_FicarSemCandidato(CenarioTransferencia cenario, LancamentoConta linha)
    {
        cenario.Transferir(linha).Desfazer().Should().Succeed();

        cenario.Apontar().Should().BeEmpty();
    }

    // O par desfeito também não empata: a saída só tem a outra entrada.
    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_ParDesfeitoEOutraEntrada_Deve_ApontarASaidaComAOutra(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransferenciaPropria transferenciaDesfeita = cenario.Transferir(linha);
        transferenciaDesfeita.Desfazer().Should().Succeed();
        TransacaoConta outraEntrada = cenario.Receber(linha);

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        CandidatoTransferenciaPropria candidato = result.Should().ContainSingle().Which;
        candidato.Par.IdSaida.Should().Be(transferenciaDesfeita.IdSaida);
        candidato.Par.IdEntrada.Should().Be(outraEntrada.Id);
        candidato.EhConclusivo.Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_ParDesfeitoEOutraSaida_Deve_ApontarAEntradaComAOutra(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransferenciaPropria transferenciaDesfeita = cenario.Transferir(linha);
        transferenciaDesfeita.Desfazer().Should().Succeed();
        TransacaoConta outraSaida = cenario.Enviar(cenario.Nomear(linha));

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        CandidatoTransferenciaPropria candidato = result.Should().ContainSingle().Which;
        candidato.Par.IdSaida.Should().Be(outraSaida.Id);
        candidato.Par.IdEntrada.Should().Be(transferenciaDesfeita.IdEntrada);
        candidato.EhConclusivo.Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_SaidaParaEmpresaComNomeDoUsuario_Deve_FicarSemCandidato(
        CenarioTransferencia cenario,
        Empresa empresa,
        LancamentoConta linha)
    {
        LancamentoConta linhaComNome = cenario.Nomear(linha);
        cenario.Enviar(empresa.MontarLinhaComCnpj(linhaComNome));
        cenario.Receber(linhaComNome);

        cenario.Apontar(empresa.MontarEmpresasUsuario()).Should().BeEmpty();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_EntradaVindaDaEmpresa_Deve_FicarSemCandidato(
        CenarioTransferencia cenario,
        Empresa empresa,
        LancamentoConta linha)
    {
        LancamentoConta linhaComNome = cenario.Nomear(linha);
        cenario.Enviar(linhaComNome);
        cenario.Receber(empresa.MontarLinhaComCnpj(linhaComNome));

        cenario.Apontar(empresa.MontarEmpresasUsuario()).Should().BeEmpty();
    }

    // Sem o filtro, a renda de mesmo valor e data empataria com a entrada da transferência.
    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_ParProprioEEntradaDaEmpresa_Deve_ApontarApenasOParProprioComoUnico(
        CenarioTransferencia cenario,
        Empresa empresa,
        LancamentoConta linha)
    {
        LancamentoConta linhaComNome = cenario.Nomear(linha);
        TransacaoConta saida = cenario.Enviar(linhaComNome);
        TransacaoConta entrada = cenario.Receber(linhaComNome);
        cenario.Receber(empresa.MontarLinhaComCnpj(linhaComNome));

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar(empresa.MontarEmpresasUsuario());

        CandidatoTransferenciaPropria candidato = result.Should().ContainSingle().Which;
        candidato.Par.IdSaida.Should().Be(saida.Id);
        candidato.Par.IdEntrada.Should().Be(entrada.Id);
        candidato.EhConclusivo.Should().BeTrue();
    }

    // O Usuario gera o próprio id, diferente do que o fixture congela para as transações.
    [Theory, UsuarioUnicoAutoData]
    public void Apontar_Quando_TransacaoDeOutroUsuario_Deve_LancarExcecao(Usuario usuario, TransacoesDeTeste transacoesOutroUsuario, LancamentoConta linha)
    {
        TransacaoConta transacaoOutroUsuario = transacoesOutroUsuario.DaConta(linha.SemCategoria());

        Action act = () => CandidatosTransferenciaPropriaService.Apontar(
            usuario,
            [transacaoOutroUsuario],
            despesasPagas: [],
            new PagamentosFaturas(usuario.Id, pagamentos: []),
            new TransferenciasProprias(usuario.Id, transferencias: []),
            new EmpresasUsuario(usuario.Id, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transacoesConta");
    }

    [Theory, DomainAutoData]
    public void Apontar_Quando_DespesaDeOutroUsuario_Deve_LancarExcecao(Usuario usuario, DespesaSimples despesaOutroUsuario)
    {
        Action act = () => CandidatosTransferenciaPropriaService.Apontar(
            usuario,
            transacoesConta: [],
            [despesaOutroUsuario],
            new PagamentosFaturas(usuario.Id, pagamentos: []),
            new TransferenciasProprias(usuario.Id, transferencias: []),
            new EmpresasUsuario(usuario.Id, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("despesasPagas");
    }

    [Theory, DomainAutoData]
    public void Apontar_Quando_PagamentosFaturasDeOutroUsuario_Deve_LancarExcecao(Usuario usuario, IdUsuario idOutroUsuario)
    {
        Action act = () => CandidatosTransferenciaPropriaService.Apontar(
            usuario,
            transacoesConta: [],
            despesasPagas: [],
            new PagamentosFaturas(idOutroUsuario, pagamentos: []),
            new TransferenciasProprias(usuario.Id, transferencias: []),
            new EmpresasUsuario(usuario.Id, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("pagamentosFaturas");
    }

    [Theory, DomainAutoData]
    public void Apontar_Quando_TransferenciasDeOutroUsuario_Deve_LancarExcecao(Usuario usuario, IdUsuario idOutroUsuario)
    {
        Action act = () => CandidatosTransferenciaPropriaService.Apontar(
            usuario,
            transacoesConta: [],
            despesasPagas: [],
            new PagamentosFaturas(usuario.Id, pagamentos: []),
            new TransferenciasProprias(idOutroUsuario, transferencias: []),
            new EmpresasUsuario(usuario.Id, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transferencias");
    }

    [Theory, DomainAutoData]
    public void Apontar_Quando_EmpresasDeOutroUsuario_Deve_LancarExcecao(Usuario usuario, IdUsuario idOutroUsuario)
    {
        Action act = () => CandidatosTransferenciaPropriaService.Apontar(
            usuario,
            transacoesConta: [],
            despesasPagas: [],
            new PagamentosFaturas(usuario.Id, pagamentos: []),
            new TransferenciasProprias(usuario.Id, transferencias: []),
            new EmpresasUsuario(idOutroUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("empresasUsuario");
    }

    private static void Vincular(Transacao transacao, Despesa despesa, CartoesUsuario cartoesUsuario)
    {
        VinculoTransacaoService
            .Vincular(
                transacao,
                despesa,
                despesaQueUsaATransacao: Maybe<Despesa>.None,
                new PagamentosFaturas(despesa.IdUsuario, pagamentos: []),
                transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
                empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
                cartoesUsuario,
                refazerVinculoDesfeito: false)
            .Should()
            .Succeed();
    }
}
