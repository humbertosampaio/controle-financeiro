using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Transferencias;

public sealed class TransferenciasPropriasTests
{
    [Theory, TransferenciaAutoData]
    public void Construtor_Quando_TransferenciaDeOutroUsuario_Deve_LancarExcecao(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransferenciaPropria transferenciaOutroUsuario = cenario.Transferir(linha);

        Action act = () => _ = new TransferenciasProprias(IdUsuario.FromNewVersion7Guid(), [transferenciaOutroUsuario]);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transferencias");
    }

    [Theory, TransferenciaAutoData]
    public void Construtor_Quando_SaidaEmDuasVigentes_Deve_LancarExcecao(CenarioTransferencia cenario, Usuario usuario, LancamentoConta linha)
    {
        TransacaoConta saida = cenario.Enviar(cenario.Nomear(linha));
        TransferenciaPropria transferencia = Registrar(usuario, saida, cenario.Receber(linha));
        TransferenciaPropria transferenciaMesmaSaida = Registrar(usuario, saida, cenario.Receber(linha));

        Action act = () => _ = new TransferenciasProprias(usuario.Id, [transferencia, transferenciaMesmaSaida]);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("transferencias")
            .WithMessage("Uma transação está em mais de uma transferência vigente.*");
    }

    [Theory, TransferenciaAutoData]
    public void Construtor_Quando_EntradaEmDuasVigentes_Deve_LancarExcecao(CenarioTransferencia cenario, Usuario usuario, LancamentoConta linha)
    {
        LancamentoConta linhaComNome = cenario.Nomear(linha);
        TransacaoConta entrada = cenario.Receber(linha);
        TransferenciaPropria transferencia = Registrar(usuario, cenario.Enviar(linhaComNome), entrada);
        TransferenciaPropria transferenciaMesmaEntrada = Registrar(usuario, cenario.Enviar(linhaComNome), entrada);

        Action act = () => _ = new TransferenciasProprias(usuario.Id, [transferencia, transferenciaMesmaEntrada]);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("transferencias")
            .WithMessage("Uma transação está em mais de uma transferência vigente.*");
    }

    [Theory, TransferenciaAutoData]
    public void Construtor_Quando_TransacaoEmUmaDesfeitaEUmaVigente_Deve_ReunirAsDuas(CenarioTransferencia cenario, Usuario usuario, LancamentoConta linha)
    {
        TransferenciaPropria transferenciaDesfeita = cenario.Transferir(linha);
        transferenciaDesfeita.Desfazer().Should().Succeed();
        cenario.Receber(linha);
        TransferenciaPropria transferenciaVigente = cenario.Transferencias.RegistrarConclusivas(cenario.Apontar()).Single();

        TransferenciasProprias sut = new(usuario.Id, [transferenciaDesfeita, transferenciaVigente]);

        sut.Should().Equal(transferenciaDesfeita, transferenciaVigente);
        transferenciaVigente.IdSaida.Should().Be(transferenciaDesfeita.IdSaida);
    }

    [Theory, DomainAutoData]
    public void ConferirDono_Quando_OutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, IdUsuario idOutroUsuario, string nomeParametro)
    {
        TransferenciasProprias sut = new(idUsuario, transferencias: []);

        Action act = () => sut.ConferirDono(idOutroUsuario, nomeParametro);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName(nomeParametro);
    }

    [Theory, TransferenciaAutoData]
    public void ObterDaTransacao_Quando_Vigente_Deve_AcharPelasDuasPontas(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransferenciaPropria transferencia = cenario.Transferir(linha);
        TransferenciasProprias sut = cenario.Transferencias;

        sut.ObterDaTransacao(transferencia.IdSaida).Should().HaveValue(transferencia);
        sut.ObterDaTransacao(transferencia.IdEntrada).Should().HaveValue(transferencia);
        sut.UsaTransacao(transferencia.IdSaida).Should().BeTrue();
        sut.UsaTransacao(transferencia.IdEntrada).Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void ObterDaTransacao_Quando_Desfeita_Deve_FicarVazio(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransferenciaPropria transferencia = cenario.Transferir(linha);
        transferencia.Desfazer().Should().Succeed();
        TransferenciasProprias sut = cenario.Transferencias;

        sut.ObterDaTransacao(transferencia.IdSaida).Should().HaveNoValue();
        sut.UsaTransacao(transferencia.IdSaida).Should().BeFalse();
    }

    [Theory, TransferenciaAutoData]
    public void FoiDesfeita_Quando_ParDesfeito_Deve_SerVerdadeiro(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransferenciaPropria transferencia = cenario.Transferir(linha);
        transferencia.Desfazer().Should().Succeed();

        cenario.Transferencias.FoiDesfeita(transferencia.Par).Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void FoiDesfeita_Quando_ParVigente_Deve_SerFalso(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransferenciaPropria transferencia = cenario.Transferir(linha);

        cenario.Transferencias.FoiDesfeita(transferencia.Par).Should().BeFalse();
    }

    [Theory, TransferenciaAutoData]
    public void RegistrarConclusivas_Quando_CandidatoConclusivo_Deve_CriarATransferenciaVigente(
        CenarioTransferencia cenario,
        Usuario usuario,
        LancamentoConta linha)
    {
        LancamentoConta linhaComNome = cenario.Nomear(linha);
        TransacaoConta saida = cenario.Enviar(linhaComNome);
        TransacaoConta entrada = cenario.Receber(linhaComNome);
        TransferenciasProprias sut = cenario.Transferencias;

        IReadOnlyList<TransferenciaPropria> result = sut.RegistrarConclusivas(cenario.Apontar());

        TransferenciaPropria transferenciaCriada = result.Should().ContainSingle().Which;
        transferenciaCriada.IdUsuario.Should().Be(usuario.Id);
        transferenciaCriada.IdSaida.Should().Be(saida.Id);
        transferenciaCriada.IdEntrada.Should().Be(entrada.Id);
        transferenciaCriada.EhVigente.Should().BeTrue();
        sut.Should().Equal(transferenciaCriada);
    }

    [Theory, TransferenciaAutoData]
    public void RegistrarConclusivas_Quando_SaidaSemNome_Deve_NaoCriar(CenarioTransferencia cenario, LancamentoConta linha)
    {
        cenario.Enviar(linha);
        cenario.Receber(linha);
        TransferenciasProprias sut = cenario.Transferencias;

        sut.RegistrarConclusivas(cenario.Apontar()).Should().BeEmpty();
        sut.Should().BeEmpty();
    }

    [Theory, TransferenciaAutoData]
    public void RegistrarConclusivas_Quando_Empate_Deve_NaoCriar(CenarioTransferencia cenario, LancamentoConta linha)
    {
        LancamentoConta linhaComNome = cenario.Nomear(linha);
        cenario.Enviar(linhaComNome);
        cenario.Receber(linhaComNome);
        cenario.Receber(linhaComNome);
        TransferenciasProprias sut = cenario.Transferencias;

        sut.RegistrarConclusivas(cenario.Apontar()).Should().BeEmpty();
        sut.Should().BeEmpty();
    }

    [Theory, TransferenciaAutoData]
    public void RegistrarConclusivas_Quando_ApenasSaidaOcupada_Deve_LancarExcecao(CenarioTransferencia cenario, Usuario usuario, LancamentoConta linha)
    {
        TransacaoConta saida = cenario.Enviar(cenario.Nomear(linha));
        TransferenciasProprias sut = new(usuario.Id, [Registrar(usuario, saida, cenario.Receber(linha))]);
        IReadOnlyList<CandidatoTransferenciaPropria> candidatos = Apontar(usuario, saida, cenario.Receber(linha));

        Action act = () => sut.RegistrarConclusivas(candidatos);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("candidatos")
            .WithMessage("Uma ponta do candidato já está numa transferência vigente.*");
    }

    [Theory, TransferenciaAutoData]
    public void RegistrarConclusivas_Quando_ApenasEntradaOcupada_Deve_LancarExcecao(CenarioTransferencia cenario, Usuario usuario, LancamentoConta linha)
    {
        LancamentoConta linhaComNome = cenario.Nomear(linha);
        TransacaoConta entrada = cenario.Receber(linha);
        TransferenciasProprias sut = new(usuario.Id, [Registrar(usuario, cenario.Enviar(linhaComNome), entrada)]);
        IReadOnlyList<CandidatoTransferenciaPropria> candidatos = Apontar(usuario, cenario.Enviar(linhaComNome), entrada);

        Action act = () => sut.RegistrarConclusivas(candidatos);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("candidatos")
            .WithMessage("Uma ponta do candidato já está numa transferência vigente.*");
    }

    [Theory, TransferenciaAutoData]
    public void RegistrarConclusivas_Quando_CandidatoDeOutroUsuario_Deve_LancarExcecao(CenarioTransferencia cenario, LancamentoConta linha)
    {
        cenario.Enviar(linha);
        cenario.Receber(linha);
        TransferenciasProprias sut = new(IdUsuario.FromNewVersion7Guid(), transferencias: []);

        Action act = () => sut.RegistrarConclusivas(cenario.Apontar());

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("candidatos");
    }

    [Theory, TransferenciaAutoData]
    public void RegistrarConclusivas_Quando_ParJaDesfeito_Deve_LancarExcecao(CenarioTransferencia cenario, LancamentoConta linha)
    {
        LancamentoConta linhaComNome = cenario.Nomear(linha);
        cenario.Enviar(linhaComNome);
        cenario.Receber(linhaComNome);
        IReadOnlyList<CandidatoTransferenciaPropria> candidatos = cenario.Apontar();
        cenario.Transferencias.RegistrarConclusivas(candidatos).Single().Desfazer().Should().Succeed();

        Action act = () => cenario.Transferencias.RegistrarConclusivas(candidatos);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("candidatos")
            .WithMessage("O usuário já desfez a transferência do candidato.*");
    }

    /// <summary>A transferência entre as duas, como se o usuário não tivesse outra.</summary>
    private static TransferenciaPropria Registrar(Usuario usuario, TransacaoConta saida, TransacaoConta entrada)
    {
        return new TransferenciasProprias(usuario.Id, transferencias: [])
            .RegistrarConclusivas(Apontar(usuario, saida, entrada))
            .Single();
    }

    /// <summary>O candidato entre as duas, apontado sem ver as outras transações nem as transferências do usuário.</summary>
    private static IReadOnlyList<CandidatoTransferenciaPropria> Apontar(Usuario usuario, TransacaoConta saida, TransacaoConta entrada)
    {
        return CandidatosTransferenciaPropriaService.Apontar(
            usuario,
            [saida, entrada],
            despesasPagas: [],
            new PagamentosFaturas(usuario.Id, pagamentos: []),
            new TransferenciasProprias(usuario.Id, transferencias: []),
            new EmpresasUsuario(usuario.Id, empresas: []));
    }
}
