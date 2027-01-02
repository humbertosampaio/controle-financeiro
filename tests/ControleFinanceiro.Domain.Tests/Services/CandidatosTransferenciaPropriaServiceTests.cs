using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Contas;
using ControleFinanceiro.Tests.Shared.Empresas;
using ControleFinanceiro.Tests.Shared.PagamentosFatura;
using ControleFinanceiro.Tests.Shared.Transacoes;
using ControleFinanceiro.Tests.Shared.Transferencias;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class CandidatosTransferenciaPropriaServiceTests
{
    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_SaidaEEntradaComprovadas_Deve_ApontarOParConclusivo(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransacaoConta saida = cenario.Enviar(linha);
        TransacaoConta entrada = cenario.Receber(linha);

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        CandidatoTransferenciaPropria candidato = result.Should().ContainSingle().Which;
        candidato.Par.IdSaida.Should().Be(saida.Id);
        candidato.Par.IdEntrada.Should().Be(entrada.Id);
        candidato.EhParUnico.Should().BeTrue();
        candidato.Prova.EvidenciaSaida.Should().Be(EvidenciaContaPropria.Comprovada);
        candidato.Prova.EvidenciaEntrada.Should().Be(EvidenciaContaPropria.Comprovada);
        candidato.TemMesmaData.Should().BeTrue();
        candidato.EhConclusivo.Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_ComprovadasEmDatasDiferentes_Deve_ApontarOParConclusivo(CenarioTransferencia cenario, LancamentoConta linha)
    {
        cenario.Enviar(linha);
        cenario.Receber(linha, diasDepois: 1);

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        CandidatoTransferenciaPropria candidato = result.Should().ContainSingle().Which;
        candidato.TemMesmaData.Should().BeFalse();
        candidato.EhConclusivo.Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_DuasEntradasParaASaida_Deve_ApontarOsDoisParesComoEmpate(CenarioTransferencia cenario, LancamentoConta linha)
    {
        cenario.Enviar(linha);
        TransacaoConta entrada = cenario.Receber(linha);
        TransacaoConta outraEntrada = cenario.Receber(linha);

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        result.Select(c => c.Par.IdEntrada).Should().Equal(entrada.Id, outraEntrada.Id);
        result.Should().OnlyContain(c => !c.EhParUnico && !c.EhConclusivo);
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_DuasSaidasParaAEntrada_Deve_ApontarOsDoisParesComoEmpate(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransacaoConta saida = cenario.Enviar(linha);
        TransacaoConta outraSaida = cenario.Enviar(linha);
        cenario.Receber(linha);

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        result.Select(c => c.Par.IdSaida).Should().Equal(saida.Id, outraSaida.Id);
        result.Should().OnlyContain(c => !c.EhParUnico && !c.EhConclusivo);
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_SaidaSemTitularidade_Deve_ApontarOParNaoConclusivo(CenarioTransferencia cenario, LancamentoConta linha)
    {
        cenario.Enviar(linha, Contraparte.DoTexto(linha.Contraparte.Texto));
        cenario.Receber(linha);

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        CandidatoTransferenciaPropria candidato = result.Should().ContainSingle().Which;
        candidato.Prova.EvidenciaSaida.Should().Be(EvidenciaContaPropria.TitularidadeNaoInformada);
        candidato.Prova.EvidenciaEntrada.Should().Be(EvidenciaContaPropria.Comprovada);
        candidato.EhParUnico.Should().BeTrue();
        candidato.EhConclusivo.Should().BeFalse();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_EntradaSemTitularidade_Deve_ApontarOParNaoConclusivo(CenarioTransferencia cenario, LancamentoConta linha)
    {
        cenario.Enviar(linha);
        cenario.Receber(linha, Contraparte.DoTexto(linha.Contraparte.Texto));

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        CandidatoTransferenciaPropria candidato = result.Should().ContainSingle().Which;
        candidato.Prova.EvidenciaEntrada.Should().Be(EvidenciaContaPropria.TitularidadeNaoInformada);
        candidato.Prova.EvidenciaSaida.Should().Be(EvidenciaContaPropria.Comprovada);
        candidato.EhParUnico.Should().BeTrue();
        candidato.EhConclusivo.Should().BeFalse();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_SaidaSemBanco_Deve_ApontarOParNaoConclusivo(CenarioTransferencia cenario, LancamentoConta linha)
    {
        cenario.Enviar(linha, Contraparte.DeMesmaTitularidade(linha.Contraparte.Texto, ispb: null));
        cenario.Receber(linha);

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        CandidatoTransferenciaPropria candidato = result.Should().ContainSingle().Which;
        candidato.Prova.EvidenciaSaida.Should().Be(EvidenciaContaPropria.BancoNaoInformado);
        candidato.Prova.EvidenciaEntrada.Should().Be(EvidenciaContaPropria.Comprovada);
        candidato.EhParUnico.Should().BeTrue();
        candidato.EhConclusivo.Should().BeFalse();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_EntradaSemBanco_Deve_ApontarOParNaoConclusivo(CenarioTransferencia cenario, LancamentoConta linha)
    {
        cenario.Enviar(linha);
        cenario.Receber(linha, Contraparte.DeMesmaTitularidade(linha.Contraparte.Texto, ispb: null));

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        CandidatoTransferenciaPropria candidato = result.Should().ContainSingle().Which;
        candidato.Prova.EvidenciaEntrada.Should().Be(EvidenciaContaPropria.BancoNaoInformado);
        candidato.Prova.EvidenciaSaida.Should().Be(EvidenciaContaPropria.Comprovada);
        candidato.EhParUnico.Should().BeTrue();
        candidato.EhConclusivo.Should().BeFalse();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_SaidaParaOutraPessoa_Deve_FicarSemCandidato(CenarioTransferencia cenario, LancamentoConta linha)
    {
        cenario.Enviar(linha, Contraparte.DeOutraTitularidade(linha.Contraparte.Texto));
        cenario.Receber(linha);

        cenario.Apontar().Should().BeEmpty();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_EntradaDeOutraPessoa_Deve_FicarSemCandidato(CenarioTransferencia cenario, LancamentoConta linha)
    {
        cenario.Enviar(linha);
        cenario.Receber(linha, Contraparte.DeOutraTitularidade(linha.Contraparte.Texto));

        cenario.Apontar().Should().BeEmpty();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_EntradaApenasEmContaDeOutroBanco_Deve_FicarSemCandidato(CenarioTransferencia cenario, SufixoConta outroFinal, LancamentoConta linha)
    {
        cenario.Enviar(linha);
        cenario.ReceberEm(cenario.ContaDestino.EmOutroBanco().OutroFinal(outroFinal), linha);

        cenario.Apontar().Should().BeEmpty();
    }

    // O dinheiro foi para o banco que a saída informa: a entrada no outro não disputa o par.
    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_EntradaEmContaDeOutroBanco_Deve_ApontarApenasADoBancoDaSaida(CenarioTransferencia cenario, SufixoConta outroFinal, LancamentoConta linha)
    {
        TransacaoConta saida = cenario.Enviar(linha);
        TransacaoConta entrada = cenario.Receber(linha);
        cenario.ReceberEm(cenario.ContaDestino.EmOutroBanco().OutroFinal(outroFinal), linha);

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        CandidatoTransferenciaPropria candidato = result.Should().ContainSingle().Which;
        candidato.Par.IdSaida.Should().Be(saida.Id);
        candidato.Par.IdEntrada.Should().Be(entrada.Id);
        candidato.EhConclusivo.Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_EntradasEmDuasContasDoMesmoBanco_Deve_ApontarOsDoisParesComoEmpate(CenarioTransferencia cenario, SufixoConta outroFinal, LancamentoConta linha)
    {
        cenario.Enviar(linha);
        TransacaoConta entrada = cenario.Receber(linha);
        TransacaoConta outraEntrada = cenario.ReceberEm(cenario.ContaDestino.OutroFinal(outroFinal), linha);

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        result.Select(c => c.Par.IdEntrada).Should().Equal(entrada.Id, outraEntrada.Id);
        result.Should().OnlyContain(c => !c.EhParUnico && !c.EhConclusivo);
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_DuasSaidasEUmaEntradaEmCadaContaDoMesmoBanco_Deve_ApontarDoisConclusivosSemRepetirTransacao(CenarioTransferencia cenario, SufixoConta outroFinal, LancamentoConta linha)
    {
        TransacaoConta saida = cenario.Enviar(linha);
        TransacaoConta outraSaida = cenario.Enviar(linha);
        TransacaoConta entrada = cenario.Receber(linha);
        TransacaoConta outraEntrada = cenario.ReceberEm(cenario.ContaDestino.OutroFinal(outroFinal), linha);

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        result.Select(c => c.Par.IdSaida).Should().BeEquivalentTo([saida.Id, outraSaida.Id]);
        result.Select(c => c.Par.IdEntrada).Should().BeEquivalentTo([entrada.Id, outraEntrada.Id]);
        result.Should().OnlyContain(c => c.EhParUnico && c.EhConclusivo);
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_ContasDoMesmoBanco_Deve_ApontarOParConclusivo(
        [Frozen] Banco banco,
        CenarioTransferencia cenario,
        LancamentoConta linha)
    {
        cenario.Contas.Should().OnlyContain(conta => conta.Banco == banco);
        cenario.Enviar(linha);
        cenario.Receber(linha);

        cenario.Apontar().Should().ContainSingle().Which.EhConclusivo.Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_ContasDeBancosDiferentes_Deve_ApontarOParConclusivo(
        Usuario usuario,
        TransacoesDeTeste transacoes,
        ContaBancaria contaOrigem,
        LancamentoConta linha)
    {
        CenarioTransferencia cenario = new(usuario, transacoes, contaOrigem, contaOrigem.EmOutroBanco());
        cenario.Enviar(linha);
        cenario.Receber(linha);

        cenario.Apontar().Should().ContainSingle().Which.EhConclusivo.Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_EntradaSemTitularidadeDisputaASaidaDoParComprovado_Deve_ApontarApenasOComprovado(CenarioTransferencia cenario, LancamentoConta linha)
    {
        cenario.Enviar(linha);
        TransacaoConta entrada = cenario.Receber(linha);
        cenario.Receber(linha, Contraparte.DoTexto(linha.Contraparte.Texto));

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        CandidatoTransferenciaPropria candidato = result.Should().ContainSingle().Which;
        candidato.Par.IdEntrada.Should().Be(entrada.Id);
        candidato.EhParUnico.Should().BeTrue();
        candidato.EhConclusivo.Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_SaidaSemTitularidadeDisputaAEntradaDoParComprovado_Deve_ApontarApenasOComprovado(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransacaoConta saida = cenario.Enviar(linha);
        cenario.Enviar(linha, Contraparte.DoTexto(linha.Contraparte.Texto));
        cenario.Receber(linha);

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        CandidatoTransferenciaPropria candidato = result.Should().ContainSingle().Which;
        candidato.Par.IdSaida.Should().Be(saida.Id);
        candidato.EhParUnico.Should().BeTrue();
        candidato.EhConclusivo.Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_SaidaSemEntradaDeMesmoValor_Deve_FicarSemCandidato(CenarioTransferencia cenario, LancamentoConta linha)
    {
        decimal valorComUmCentavoAMais = decimal.Abs(linha.Valor) + 0.01m;
        cenario.Enviar(linha);
        cenario.Receber(linha.NaContaComValor(linha.Data, valorComUmCentavoAMais));

        cenario.Apontar().Should().BeEmpty();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_SaidaJaPagouUmaSimples_Deve_FicarSemCandidato(
        CenarioTransferencia cenario,
        DespesaSimples simples,
        LancamentoConta linha)
    {
        TransacaoConta saida = cenario.Enviar(linha);
        cenario.Receber(linha);
        Vincular(saida, simples, new CartoesUsuario(simples.IdUsuario, cartoes: []));

        cenario.Apontar(simples).Should().BeEmpty();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_SaidaJaPagouUmaFatura_Deve_FicarSemCandidato(
        CenarioTransferencia cenario,
        Cartao cartao,
        MesReferencia mesVencimento,
        LancamentoConta linha)
    {
        TransacaoConta saida = cenario.Enviar(linha);
        cenario.Receber(linha);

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

    // Sem olhar os dados, a regra registraria os pares cruzados, que descrevem os mesmos movimentos que o usuário desfez.
    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_TransferenciasDeMesmosDadosDesfeitas_Deve_FicarSemCandidato(CenarioTransferencia cenario, LancamentoConta linha)
    {
        cenario.Enviar(linha);
        cenario.Enviar(linha);
        cenario.Receber(linha);
        cenario.Receber(linha);
        IReadOnlyList<TransferenciaPropria> transferencias = cenario.Transferencias.RegistrarConclusivas(cenario.Apontar());
        transferencias.Should().HaveCount(2);
        transferencias.Should().AllSatisfy(transferencia => transferencia.Desfazer().Should().Succeed());

        cenario.Apontar().Should().BeEmpty();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_ParDeMesmosDadosQueADesfeita_Deve_FicarSemCandidato(CenarioTransferencia cenario, LancamentoConta linha)
    {
        cenario.Transferir(linha).Desfazer().Should().Succeed();
        cenario.Enviar(linha);
        cenario.Receber(linha);

        cenario.Apontar().Should().BeEmpty();
    }

    // As cruzadas não têm os mesmos dados das desfeitas, mas as datas delas são mais distantes.
    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_TransferenciasDeDiasVizinhosDesfeitas_Deve_ApontarAsCruzadasNaoConclusivas(CenarioTransferencia cenario, LancamentoConta linha)
    {
        LancamentoConta linhaDiaSeguinte = linha.NaContaComValor(linha.Data.AddDays(1), linha.Valor);
        TransferenciaPropria transferencia = cenario.Transferir(linha);
        TransferenciaPropria transferenciaDiaSeguinte = cenario.Transferir(linhaDiaSeguinte);
        transferencia.Desfazer().Should().Succeed();
        transferenciaDiaSeguinte.Desfazer().Should().Succeed();

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        (IdTransacao, IdTransacao)[] paresCruzados =
        [
            (transferencia.IdSaida, transferenciaDiaSeguinte.IdEntrada),
            (transferenciaDiaSeguinte.IdSaida, transferencia.IdEntrada),
        ];
        result.Select(c => (c.Par.IdSaida, c.Par.IdEntrada)).Should().BeEquivalentTo(paresCruzados);
        result.Should().OnlyContain(c => !c.EhConclusivo);
    }

    // De outra data, a outra entrada não tem os mesmos dados da desfeita. E o par desfeito não empata: a saída só tem a outra.
    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_ParDesfeitoEOutraEntrada_Deve_ApontarASaidaComAOutra(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransferenciaPropria transferenciaDesfeita = cenario.Transferir(linha);
        transferenciaDesfeita.Desfazer().Should().Succeed();
        TransacaoConta outraEntrada = cenario.Receber(linha, diasDepois: 1);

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
        TransacaoConta outraSaida = cenario.Enviar(linha.NaContaComValor(linha.Data.AddDays(-1), linha.Valor));

        IReadOnlyList<CandidatoTransferenciaPropria> result = cenario.Apontar();

        CandidatoTransferenciaPropria candidato = result.Should().ContainSingle().Which;
        candidato.Par.IdSaida.Should().Be(outraSaida.Id);
        candidato.Par.IdEntrada.Should().Be(transferenciaDesfeita.IdEntrada);
        candidato.EhConclusivo.Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_SaidaParaAEmpresa_Deve_FicarSemCandidato(
        CenarioTransferencia cenario,
        Empresa empresa,
        LancamentoConta linha)
    {
        cenario.Enviar(empresa.MontarLinhaComCnpj(linha));
        cenario.Receber(linha);

        cenario.Apontar(empresa.MontarEmpresasUsuario()).Should().BeEmpty();
    }

    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_EntradaVindaDaEmpresa_Deve_FicarSemCandidato(
        CenarioTransferencia cenario,
        Empresa empresa,
        LancamentoConta linha)
    {
        cenario.Enviar(linha);
        cenario.Receber(empresa.MontarLinhaComCnpj(linha));

        cenario.Apontar(empresa.MontarEmpresasUsuario()).Should().BeEmpty();
    }

    // Sem o filtro, a renda de mesmo valor e data empataria com a entrada da transferência.
    [Theory, TransferenciaAutoData]
    public void Apontar_Quando_ParProprioEEntradaDaEmpresa_Deve_ApontarApenasOParProprioComoUnico(
        CenarioTransferencia cenario,
        Empresa empresa,
        LancamentoConta linha)
    {
        TransacaoConta saida = cenario.Enviar(linha);
        TransacaoConta entrada = cenario.Receber(linha);
        cenario.Receber(empresa.MontarLinhaComCnpj(linha));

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
            new ContasUsuario(usuario.Id, contas: []),
            [transacaoOutroUsuario],
            despesasPagas: [],
            new PagamentosFaturas(usuario.Id, pagamentos: []),
            new TransferenciasProprias(usuario.Id, transferencias: []),
            new EmpresasUsuario(usuario.Id, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transacoesConta");
    }

    [Theory, DomainAutoData]
    public void Apontar_Quando_DespesaDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, DespesaSimples despesaOutroUsuario)
    {
        Action act = () => CandidatosTransferenciaPropriaService.Apontar(
            new ContasUsuario(idUsuario, contas: []),
            transacoesConta: [],
            [despesaOutroUsuario],
            new PagamentosFaturas(idUsuario, pagamentos: []),
            new TransferenciasProprias(idUsuario, transferencias: []),
            new EmpresasUsuario(idUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("despesasPagas");
    }

    [Theory, DomainAutoData]
    public void Apontar_Quando_PagamentosFaturasDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, IdUsuario idOutroUsuario)
    {
        Action act = () => CandidatosTransferenciaPropriaService.Apontar(
            new ContasUsuario(idUsuario, contas: []),
            transacoesConta: [],
            despesasPagas: [],
            new PagamentosFaturas(idOutroUsuario, pagamentos: []),
            new TransferenciasProprias(idUsuario, transferencias: []),
            new EmpresasUsuario(idUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("pagamentosFaturas");
    }

    [Theory, DomainAutoData]
    public void Apontar_Quando_TransferenciasDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, IdUsuario idOutroUsuario)
    {
        Action act = () => CandidatosTransferenciaPropriaService.Apontar(
            new ContasUsuario(idUsuario, contas: []),
            transacoesConta: [],
            despesasPagas: [],
            new PagamentosFaturas(idUsuario, pagamentos: []),
            new TransferenciasProprias(idOutroUsuario, transferencias: []),
            new EmpresasUsuario(idUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transferencias");
    }

    [Theory, DomainAutoData]
    public void Apontar_Quando_EmpresasDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, IdUsuario idOutroUsuario)
    {
        Action act = () => CandidatosTransferenciaPropriaService.Apontar(
            new ContasUsuario(idUsuario, contas: []),
            transacoesConta: [],
            despesasPagas: [],
            new PagamentosFaturas(idUsuario, pagamentos: []),
            new TransferenciasProprias(idUsuario, transferencias: []),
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
