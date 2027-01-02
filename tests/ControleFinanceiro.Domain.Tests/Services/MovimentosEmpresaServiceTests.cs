using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Empresas;
using ControleFinanceiro.Tests.Shared.PagamentosFatura;
using ControleFinanceiro.Tests.Shared.Transacoes;
using ControleFinanceiro.Tests.Shared.Transferencias;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class MovimentosEmpresaServiceTests
{
    [Theory, EmpresaAutoData]
    public void Listar_Quando_EntradaLivre_Deve_SerRenda(Empresa empresa, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta entrada = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoEntrada());

        MovimentoEmpresa movimento = Listar(empresa.MontarEmpresasUsuario(), entrada).Should().ContainSingle().Which;

        movimento.IdEmpresa.Should().Be(empresa.Id);
        movimento.IdTransacao.Should().Be(entrada.Id);
        movimento.Tipo.Should().Be(TipoMovimentoEmpresa.Renda);
    }

    [Theory, EmpresaAutoData]
    public void Listar_Quando_SaidaLivre_Deve_SerAporte(Empresa empresa, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta saida = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoSaida());

        MovimentoEmpresa movimento = Listar(empresa.MontarEmpresasUsuario(), saida).Should().ContainSingle().Which;

        movimento.IdEmpresa.Should().Be(empresa.Id);
        movimento.IdTransacao.Should().Be(saida.Id);
        movimento.Tipo.Should().Be(TipoMovimentoEmpresa.Aporte);
    }

    [Theory, EmpresaAutoData]
    public void Listar_Quando_EntradaMarcada_Deve_SerDevolucaoAporte(Empresa empresa, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        EmpresasUsuario empresasUsuario = empresa.MontarEmpresasUsuario();
        TransacaoConta entrada = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoEntrada());
        DevolucaoAporteService.Registrar(empresasUsuario, entrada).Should().Succeed();

        Listar(empresasUsuario, entrada).Should().ContainSingle().Which.Tipo.Should().Be(TipoMovimentoEmpresa.DevolucaoAporte);
    }

    [Theory, EmpresaAutoData]
    public void Listar_Quando_MarcaDesfeita_Deve_VoltarARenda(Empresa empresa, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        EmpresasUsuario empresasUsuario = empresa.MontarEmpresasUsuario();
        TransacaoConta entrada = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoEntrada());
        DevolucaoAporteService.Registrar(empresasUsuario, entrada).Should().Succeed();
        DevolucaoAporteService.Desfazer(empresasUsuario, entrada);

        Listar(empresasUsuario, entrada).Should().ContainSingle().Which.Tipo.Should().Be(TipoMovimentoEmpresa.Renda);
    }

    [Theory, EmpresaAutoData]
    public void Listar_Quando_EntradaMarcadaMudouDeEmpresa_Deve_SerRendaDaNova(
        Usuario usuario,
        Empresa empresaAnterior,
        Empresa empresaAtual,
        Cnpj cnpjNovo,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        EmpresasUsuario empresasUsuario = empresaAnterior.MontarEmpresasUsuario(empresaAtual);
        TransacaoConta entrada = transacoes.DaConta(empresaAnterior.MontarLinhaComCnpj(linha).ComoEntrada());
        Cnpj cnpjEntrada = empresaAnterior.Cnpj;
        DevolucaoAporteService.Registrar(empresasUsuario, entrada).Should().Succeed();
        empresasUsuario.AlterarCnpj(usuario, empresaAnterior, cnpjNovo);
        empresasUsuario.AlterarCnpj(usuario, empresaAtual, cnpjEntrada);

        MovimentoEmpresa movimento = Listar(empresasUsuario, entrada).Should().ContainSingle().Which;

        movimento.IdEmpresa.Should().Be(empresaAtual.Id);
        movimento.Tipo.Should().Be(TipoMovimentoEmpresa.Renda);
    }

    [Theory, TransferenciaAutoData]
    public void Listar_Quando_EntradaMarcadaEmTransferenciaVigente_Deve_EstarEmUso(
        Empresa empresa,
        CenarioTransferencia cenario,
        LancamentoConta linha)
    {
        TransferenciaPropria transferencia = cenario.Transferir(empresa.MontarLinhaComCnpj(linha));
        TransacaoConta entrada = cenario.ObterTransacao(transferencia.IdEntrada);
        DevolucaoAporteService.Registrar(empresa.MontarEmpresasUsuario(), entrada).Should().Succeed();

        IReadOnlyList<MovimentoEmpresa> result = ListarSaidaEEntrada(empresa, cenario, transferencia);

        result.Select(m => m.Tipo).Should().Equal(TipoMovimentoEmpresa.EmUso, TipoMovimentoEmpresa.EmUso);
    }

    [Theory, EmpresaAutoData]
    public void Listar_Quando_SaidaJaPagouDespesa_Deve_EstarEmUso(
        Empresa empresa,
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        TransacaoConta saida = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoSaida());
        Vincular(saida, despesa);

        IReadOnlyList<MovimentoEmpresa> result = MovimentosEmpresaService.Listar(
            empresa.MontarEmpresasUsuario(),
            [saida],
            [despesa],
            new PagamentosFaturas(empresa.IdUsuario, pagamentos: []),
            new TransferenciasProprias(empresa.IdUsuario, transferencias: []));

        result.Should().ContainSingle().Which.Tipo.Should().Be(TipoMovimentoEmpresa.EmUso);
    }

    [Theory, EmpresaAutoData]
    public void Listar_Quando_SaidaPagouFaturaSemDespesaPaga_Deve_EstarEmUso(
        Empresa empresa,
        Cartao cartao,
        MesReferencia mesVencimento,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        TransacaoConta saida = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoSaida());

        IReadOnlyList<MovimentoEmpresa> result = MovimentosEmpresaService.Listar(
            empresa.MontarEmpresasUsuario(),
            [saida],
            despesasPagas: [],
            cartao.MontarPagamentosFaturas(mesVencimento, saida.Id, saida.Data),
            new TransferenciasProprias(empresa.IdUsuario, transferencias: []));

        result.Should().ContainSingle().Which.Tipo.Should().Be(TipoMovimentoEmpresa.EmUso);
    }

    [Theory, TransferenciaAutoData]
    public void Listar_Quando_TransferenciaVigente_Deve_TerASaidaEAEntradaEmUso(
        Empresa empresa,
        CenarioTransferencia cenario,
        LancamentoConta linha)
    {
        TransferenciaPropria transferencia = cenario.Transferir(empresa.MontarLinhaComCnpj(linha));

        IReadOnlyList<MovimentoEmpresa> result = ListarSaidaEEntrada(empresa, cenario, transferencia);

        result.Select(m => m.Tipo).Should().Equal(TipoMovimentoEmpresa.EmUso, TipoMovimentoEmpresa.EmUso);
    }

    [Theory, TransferenciaAutoData]
    public void Listar_Quando_TransferenciaDesfeita_Deve_VoltarAporteERenda(
        Empresa empresa,
        CenarioTransferencia cenario,
        LancamentoConta linha)
    {
        TransferenciaPropria transferencia = cenario.Transferir(empresa.MontarLinhaComCnpj(linha));
        transferencia.Desfazer().Should().Succeed();

        IReadOnlyList<MovimentoEmpresa> result = ListarSaidaEEntrada(empresa, cenario, transferencia);

        result.Select(m => m.Tipo).Should().Equal(TipoMovimentoEmpresa.Aporte, TipoMovimentoEmpresa.Renda);
    }

    [Theory, EmpresaAutoData]
    public void Listar_Quando_TransacoesDeDuasEmpresas_Deve_LigarCadaUmaASua(
        Empresa empresa,
        Empresa outraEmpresa,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        TransacaoConta transacao = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoEntrada());
        TransacaoConta transacaoOutraEmpresa = transacoes.DaConta(outraEmpresa.MontarLinhaComCnpj(linha).ComoEntrada());

        IReadOnlyList<MovimentoEmpresa> result = Listar(
            empresa.MontarEmpresasUsuario(outraEmpresa),
            transacao,
            transacaoOutraEmpresa);

        result.Select(m => (m.IdTransacao, m.IdEmpresa)).Should().Equal(
            (transacao.Id, empresa.Id),
            (transacaoOutraEmpresa.Id, outraEmpresa.Id));
    }

    [Theory, EmpresaAutoData]
    public void Listar_Quando_TransacaoSemEmpresa_Deve_FicarDeFora(Empresa empresa, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta saida = transacoes.SaidaDaConta(linha, "PIX ENVIADO", "LOJA FICTICIA");

        Listar(empresa.MontarEmpresasUsuario(), saida).Should().BeEmpty();
    }

    [Theory, EmpresaAutoData]
    public void Listar_Quando_ValorZero_Deve_FicarDeFora(Empresa empresa, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        LancamentoConta linhaValorZero = empresa.MontarLinhaComCnpj(linha).NaContaComValor(linha.Data, valor: 0m);

        Listar(empresa.MontarEmpresasUsuario(), transacoes.DaConta(linhaValorZero)).Should().BeEmpty();
    }

    [Theory, UsuarioUnicoAutoData]
    public void Listar_Quando_TransacaoDeOutroUsuario_Deve_LancarExcecao(TransacoesDeTeste transacoesOutroUsuario, LancamentoConta linha)
    {
        IdUsuario idUsuario = IdUsuario.FromNewVersion7Guid();
        TransacaoConta transacaoOutroUsuario = transacoesOutroUsuario.DaConta(linha.SemCategoria());

        Action act = () => Listar(new EmpresasUsuario(idUsuario, empresas: []), transacaoOutroUsuario);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transacoesConta");
    }

    [Theory, DomainAutoData]
    public void Listar_Quando_DespesaDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, DespesaSimples despesaOutroUsuario)
    {
        Action act = () => MovimentosEmpresaService.Listar(
            new EmpresasUsuario(idUsuario, empresas: []),
            transacoesConta: [],
            [despesaOutroUsuario],
            new PagamentosFaturas(idUsuario, pagamentos: []),
            new TransferenciasProprias(idUsuario, transferencias: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("despesasPagas");
    }

    [Theory, DomainAutoData]
    public void Listar_Quando_PagamentosFaturasDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, IdUsuario idOutroUsuario)
    {
        Action act = () => MovimentosEmpresaService.Listar(
            new EmpresasUsuario(idUsuario, empresas: []),
            transacoesConta: [],
            despesasPagas: [],
            new PagamentosFaturas(idOutroUsuario, pagamentos: []),
            new TransferenciasProprias(idUsuario, transferencias: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("pagamentosFaturas");
    }

    [Theory, DomainAutoData]
    public void Listar_Quando_TransferenciasDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, IdUsuario idOutroUsuario)
    {
        Action act = () => MovimentosEmpresaService.Listar(
            new EmpresasUsuario(idUsuario, empresas: []),
            transacoesConta: [],
            despesasPagas: [],
            new PagamentosFaturas(idUsuario, pagamentos: []),
            new TransferenciasProprias(idOutroUsuario, transferencias: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transferencias");
    }

    /// <summary>Os movimentos das transações, sem nenhuma em uso.</summary>
    private static IReadOnlyList<MovimentoEmpresa> Listar(EmpresasUsuario empresasUsuario, params TransacaoConta[] transacoes)
    {
        return MovimentosEmpresaService.Listar(
            empresasUsuario,
            transacoes,
            despesasPagas: [],
            new PagamentosFaturas(empresasUsuario.IdUsuario, pagamentos: []),
            new TransferenciasProprias(empresasUsuario.IdUsuario, transferencias: []));
    }

    /// <summary>Os movimentos da saída e da entrada da transferência, nessa ordem.</summary>
    private static IReadOnlyList<MovimentoEmpresa> ListarSaidaEEntrada(
        Empresa empresa,
        CenarioTransferencia cenario,
        TransferenciaPropria transferencia)
    {
        return MovimentosEmpresaService.Listar(
            empresa.MontarEmpresasUsuario(),
            [cenario.ObterTransacao(transferencia.IdSaida), cenario.ObterTransacao(transferencia.IdEntrada)],
            despesasPagas: [],
            new PagamentosFaturas(empresa.IdUsuario, pagamentos: []),
            cenario.Transferencias);
    }

    private static void Vincular(TransacaoConta saida, DespesaSimples despesa)
    {
        VinculoTransacaoService
            .Vincular(
                saida,
                despesa,
                despesaQueUsaATransacao: Maybe<Despesa>.None,
                new PagamentosFaturas(despesa.IdUsuario, pagamentos: []),
                transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
                empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
                cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
                refazerVinculoDesfeito: false)
            .Should()
            .Succeed();
    }
}
