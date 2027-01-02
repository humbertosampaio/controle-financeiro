using ControleFinanceiro.Domain.Cartoes;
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

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class ConferenciaSaidaServiceTests
{
    [Theory, EmpresaAutoData]
    public void PodePagarOuCobrarDespesa_Quando_SaidaForaDeTransferenciaEDeEmpresa_Deve_SerVerdadeiro(
        Empresa empresa,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        TransacaoConta saida = transacoes.DaConta(linha.SemCategoria().ComoSaida());

        bool result = ConferenciaSaidaService.PodePagarOuCobrarDespesa(
            saida,
            new PagamentosFaturas(saida.IdUsuario, pagamentos: []),
            transferenciasProprias: new TransferenciasProprias(saida.IdUsuario, transferencias: []),
            empresa.MontarEmpresasUsuario());

        result.Should().BeTrue();
    }

    [Theory, EmpresaAutoData]
    public void PodePagarOuCobrarDespesa_Quando_Entrada_Deve_SerFalso(Empresa empresa, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta entrada = transacoes.DaConta(linha.SemCategoria().ComoEntrada());

        bool result = ConferenciaSaidaService.PodePagarOuCobrarDespesa(
            entrada,
            new PagamentosFaturas(entrada.IdUsuario, pagamentos: []),
            transferenciasProprias: new TransferenciasProprias(entrada.IdUsuario, transferencias: []),
            empresa.MontarEmpresasUsuario());

        result.Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void PodePagarOuCobrarDespesa_Quando_SaidaPagouFatura_Deve_SerFalso(
        Cartao cartao,
        MesReferencia mesFatura,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        TransacaoConta saida = transacoes.DaConta(linha.SemCategoria().ComoSaida());

        bool result = ConferenciaSaidaService.PodePagarOuCobrarDespesa(
            saida,
            cartao.MontarPagamentosFaturas(mesFatura, saida.Id, saida.Data),
            transferenciasProprias: new TransferenciasProprias(saida.IdUsuario, transferencias: []),
            empresasUsuario: new EmpresasUsuario(saida.IdUsuario, empresas: []));

        result.Should().BeFalse();
    }

    [Theory, TransferenciaAutoData]
    public void PodePagarOuCobrarDespesa_Quando_SaidaEmTransferenciaPropria_Deve_SerFalso(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransacaoConta saida = cenario.ObterTransacao(cenario.Transferir(linha).IdSaida);

        bool result = ConferenciaSaidaService.PodePagarOuCobrarDespesa(
            saida,
            new PagamentosFaturas(saida.IdUsuario, pagamentos: []),
            cenario.Transferencias,
            empresasUsuario: new EmpresasUsuario(saida.IdUsuario, empresas: []));

        result.Should().BeFalse();
    }

    [Theory, EmpresaAutoData]
    public void PodePagarOuCobrarDespesa_Quando_SaidaEhAporte_Deve_SerFalso(Empresa empresa, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta aporte = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoSaida());

        bool result = ConferenciaSaidaService.PodePagarOuCobrarDespesa(
            aporte,
            new PagamentosFaturas(aporte.IdUsuario, pagamentos: []),
            transferenciasProprias: new TransferenciasProprias(aporte.IdUsuario, transferencias: []),
            empresa.MontarEmpresasUsuario());

        result.Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void PodePagarOuCobrarDespesa_Quando_PagamentosFaturasDeOutroUsuario_Deve_LancarExcecao(
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        TransacaoConta saida = transacoes.DaConta(linha.SemCategoria().ComoSaida());

        Action act = () => ConferenciaSaidaService.PodePagarOuCobrarDespesa(
            saida,
            new PagamentosFaturas(IdUsuario.FromNewVersion7Guid(), pagamentos: []),
            transferenciasProprias: new TransferenciasProprias(saida.IdUsuario, transferencias: []),
            empresasUsuario: new EmpresasUsuario(saida.IdUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("pagamentosFaturas");
    }

    [Theory, TransferenciaAutoData]
    public void PodePagarOuCobrarDespesa_Quando_TransferenciasPropriasDeOutroUsuario_Deve_LancarExcecao(
        CenarioTransferencia cenario,
        LancamentoConta linha)
    {
        TransacaoConta saida = cenario.Enviar(linha);

        Action act = () => ConferenciaSaidaService.PodePagarOuCobrarDespesa(
            saida,
            new PagamentosFaturas(saida.IdUsuario, pagamentos: []),
            transferenciasProprias: new TransferenciasProprias(IdUsuario.FromNewVersion7Guid(), transferencias: []),
            empresasUsuario: new EmpresasUsuario(saida.IdUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transferenciasProprias");
    }
}
