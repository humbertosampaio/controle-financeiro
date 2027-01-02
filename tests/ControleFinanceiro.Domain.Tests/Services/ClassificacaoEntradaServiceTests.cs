using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Empresas;
using ControleFinanceiro.Tests.Shared.Transacoes;
using ControleFinanceiro.Tests.Shared.Transferencias;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class ClassificacaoEntradaServiceTests
{
    [Theory, EmpresaAutoData]
    public void Classificar_Quando_ReconhecidaNaEmpresa_Deve_SerRendaEmpresa(Empresa empresa, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta entrada = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoEntrada());

        Classificar(entrada, empresa.MontarEmpresasUsuario()).Should().Be(TipoEntrada.RendaEmpresa);
    }

    [Theory, EmpresaAutoData]
    public void Classificar_Quando_MarcadaNaEmpresa_Deve_SerDevolucaoAporte(Empresa empresa, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        EmpresasUsuario empresasUsuario = empresa.MontarEmpresasUsuario();
        TransacaoConta entrada = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoEntrada());
        DevolucaoAporteService.Registrar(empresasUsuario, entrada).Should().Succeed();

        Classificar(entrada, empresasUsuario).Should().Be(TipoEntrada.DevolucaoAporte);
    }

    [Theory, EmpresaAutoData]
    public void Classificar_Quando_InvestimentoReconhecidoNaEmpresa_Deve_SerRendaEmpresa(
        Empresa empresa,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        TransacaoConta entrada = transacoes.DaConta(
            empresa.MontarLinhaComCnpj(linha).ComoEntradaInvestimento(OperacaoInvestimento.Rendimento));

        Classificar(entrada, empresa.MontarEmpresasUsuario()).Should().Be(TipoEntrada.RendaEmpresa);
    }

    [Theory, TransferenciaAutoData]
    public void Classificar_Quando_TransferenciaVigenteDeEmpresa_Deve_SerContaPropria(
        Empresa empresa,
        CenarioTransferencia cenario,
        LancamentoConta linha)
    {
        TransferenciaPropria transferencia = cenario.Transferir(empresa.MontarLinhaComCnpj(linha));
        TransacaoConta entrada = cenario.ObterTransacao(transferencia.IdEntrada);

        TipoEntrada result = ClassificacaoEntradaService.Classificar(entrada, cenario.Transferencias, empresa.MontarEmpresasUsuario());

        result.Should().Be(TipoEntrada.ContaPropria);
    }

    [Theory, TransferenciaAutoData]
    public void Classificar_Quando_TransferenciaVigenteDeInvestimento_Deve_SerContaPropria(
        CenarioTransferencia cenario,
        LancamentoConta linha)
    {
        TransferenciaPropria transferencia = cenario.Transferir(linha.ComoEntradaInvestimento(OperacaoInvestimento.Capital));
        TransacaoConta entrada = cenario.ObterTransacao(transferencia.IdEntrada);

        TipoEntrada result = ClassificacaoEntradaService.Classificar(entrada, cenario.Transferencias, CriarSemEmpresas(entrada.IdUsuario));

        entrada.OperacaoInvestimento.Should().Be(OperacaoInvestimento.Capital);
        result.Should().Be(TipoEntrada.ContaPropria);
    }

    [Theory, TransferenciaAutoData]
    public void Classificar_Quando_TransferenciaDesfeitaDeEmpresa_Deve_VoltarARendaEmpresa(
        Empresa empresa,
        CenarioTransferencia cenario,
        LancamentoConta linha)
    {
        TransferenciaPropria transferencia = cenario.Transferir(empresa.MontarLinhaComCnpj(linha));
        transferencia.Desfazer().Should().Succeed();
        TransacaoConta entrada = cenario.ObterTransacao(transferencia.IdEntrada);

        TipoEntrada result = ClassificacaoEntradaService.Classificar(entrada, cenario.Transferencias, empresa.MontarEmpresasUsuario());

        result.Should().Be(TipoEntrada.RendaEmpresa);
    }

    [Theory, TransferenciaAutoData]
    public void Classificar_Quando_TransferenciaDesfeitaSemEmpresa_Deve_ContinuarContaPropria(
        CenarioTransferencia cenario,
        LancamentoConta linha)
    {
        TransferenciaPropria transferencia = cenario.Transferir(linha);
        transferencia.Desfazer().Should().Succeed();
        TransacaoConta entrada = cenario.ObterTransacao(transferencia.IdEntrada);

        TipoEntrada result = ClassificacaoEntradaService.Classificar(entrada, cenario.Transferencias, CriarSemEmpresas(entrada.IdUsuario));

        result.Should().Be(TipoEntrada.ContaPropria);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Classificar_Quando_RendimentoPagoPorOutraTitularidade_Deve_SerRendimento(
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        TextoObrigatorio pagador)
    {
        TransacaoConta entrada = transacoes.DaConta(linha
            .SemCategoria()
            .ComoEntradaInvestimento(OperacaoInvestimento.Rendimento)
            .ComContraparte(Contraparte.DeOutraTitularidade(pagador)));

        Classificar(entrada).Should().Be(TipoEntrada.Rendimento);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Classificar_Quando_CapitalDeMesmaTitularidade_Deve_SerCapitalInvestimento(
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        Banco banco)
    {
        TransacaoConta entrada = transacoes.DaConta(linha
            .SemCategoria()
            .ComoEntradaInvestimento(OperacaoInvestimento.Capital)
            .ComContrapartePropriaEm(banco));

        Classificar(entrada).Should().Be(TipoEntrada.CapitalInvestimento);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Classificar_Quando_MesmaTitularidadeSemTransferencia_Deve_SerContaPropria(
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        Banco banco)
    {
        TransacaoConta entrada = transacoes.DaConta(linha.SemCategoria().ComoEntrada().ComContrapartePropriaEm(banco));

        Classificar(entrada).Should().Be(TipoEntrada.ContaPropria);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Classificar_Quando_OutraTitularidade_Deve_SerTerceiro(
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        TextoObrigatorio pagador)
    {
        TransacaoConta entrada = transacoes.DaConta(
            linha.SemCategoria().ComoEntrada().ComContraparte(Contraparte.DeOutraTitularidade(pagador)));

        Classificar(entrada).Should().Be(TipoEntrada.Terceiro);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Classificar_Quando_TitularidadeNaoInformada_Deve_SerTerceiro(
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        TextoObrigatorio pagador)
    {
        TransacaoConta entrada = transacoes.DaConta(
            linha.SemCategoria().ComoEntrada().ComContraparte(Contraparte.DoTexto(pagador)));

        Classificar(entrada).Should().Be(TipoEntrada.Terceiro);
    }

    [Theory]
    [InlineUsuarioUnicoAutoData(-1)]
    [InlineUsuarioUnicoAutoData(0)]
    public void Classificar_Quando_NaoEhEntrada_Deve_LancarExcecao(int valor, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta transacao = transacoes.DaConta(linha.NaContaComValor(linha.Data, valor));

        Action act = () => Classificar(transacao);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transacao");
    }

    [Theory, UsuarioUnicoAutoData]
    public void Classificar_Quando_TransferenciasDeOutroUsuario_Deve_LancarExcecao(TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta entrada = transacoes.DaConta(linha.SemCategoria().ComoEntrada());
        TransferenciasProprias transferenciasOutroUsuario = new(IdUsuario.FromNewVersion7Guid(), transferencias: []);

        Action act = () => ClassificacaoEntradaService.Classificar(entrada, transferenciasOutroUsuario, CriarSemEmpresas(entrada.IdUsuario));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transferencias");
    }

    [Theory, UsuarioUnicoAutoData]
    public void Classificar_Quando_EmpresasDeOutroUsuario_Deve_LancarExcecao(TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta entrada = transacoes.DaConta(linha.SemCategoria().ComoEntrada());

        Action act = () => Classificar(entrada, CriarSemEmpresas(IdUsuario.FromNewVersion7Guid()));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("empresasUsuario");
    }

    [Theory, EmpresaAutoData]
    public void Classificar_Quando_RendaEDevolucao_Deve_ConcordarComOsMovimentosDaEmpresa(
        Empresa empresa,
        TransacoesDeTeste transacoes,
        LancamentoConta linhaRenda,
        LancamentoConta linhaDevolucao)
    {
        EmpresasUsuario empresasUsuario = empresa.MontarEmpresasUsuario();
        TransacaoConta renda = transacoes.DaConta(empresa.MontarLinhaComCnpj(linhaRenda).ComoEntrada());
        TransacaoConta devolucao = transacoes.DaConta(empresa.MontarLinhaComCnpj(linhaDevolucao).ComoEntrada());
        DevolucaoAporteService.Registrar(empresasUsuario, devolucao).Should().Succeed();

        IReadOnlyList<MovimentoEmpresa> movimentos = MovimentosEmpresaService.Listar(
            empresasUsuario,
            [renda, devolucao],
            despesasPagas: [],
            new PagamentosFaturas(empresa.IdUsuario, pagamentos: []),
            new TransferenciasProprias(empresa.IdUsuario, transferencias: []));

        movimentos.Select(m => m.Tipo).Should().Equal(TipoMovimentoEmpresa.Renda, TipoMovimentoEmpresa.DevolucaoAporte);
        new[] { renda, devolucao }
            .Select(entrada => Classificar(entrada, empresasUsuario))
            .Should().Equal(TipoEntrada.RendaEmpresa, TipoEntrada.DevolucaoAporte);
    }

    private static TipoEntrada Classificar(TransacaoConta entrada) => Classificar(entrada, CriarSemEmpresas(entrada.IdUsuario));

    /// <summary>O tipo da entrada de um usuário sem transferências.</summary>
    private static TipoEntrada Classificar(TransacaoConta entrada, EmpresasUsuario empresasUsuario)
    {
        return ClassificacaoEntradaService.Classificar(
            entrada,
            new TransferenciasProprias(entrada.IdUsuario, transferencias: []),
            empresasUsuario);
    }

    private static EmpresasUsuario CriarSemEmpresas(IdUsuario idUsuario) => new(idUsuario, empresas: []);
}
