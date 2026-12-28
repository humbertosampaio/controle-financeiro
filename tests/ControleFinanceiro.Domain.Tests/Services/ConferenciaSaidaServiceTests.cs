using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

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
            transferenciasProprias: new TransferenciasProprias(entrada.IdUsuario, transferencias: []),
            empresa.MontarEmpresasUsuario());

        result.Should().BeFalse();
    }

    [Theory, TransferenciaAutoData]
    public void PodePagarOuCobrarDespesa_Quando_SaidaEmTransferenciaPropria_Deve_SerFalso(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransacaoConta saida = cenario.ObterTransacao(cenario.Transferir(linha).IdSaida);

        bool result = ConferenciaSaidaService.PodePagarOuCobrarDespesa(
            saida,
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
            transferenciasProprias: new TransferenciasProprias(aporte.IdUsuario, transferencias: []),
            empresa.MontarEmpresasUsuario());

        result.Should().BeFalse();
    }

    [Theory, TransferenciaAutoData]
    public void PodePagarOuCobrarDespesa_Quando_TransferenciasPropriasDeOutroUsuario_Deve_LancarExcecao(
        CenarioTransferencia cenario,
        LancamentoConta linha)
    {
        TransacaoConta saida = cenario.Enviar(linha);

        Action act = () => ConferenciaSaidaService.PodePagarOuCobrarDespesa(
            saida,
            transferenciasProprias: new TransferenciasProprias(IdUsuario.FromNewVersion7Guid(), transferencias: []),
            empresasUsuario: new EmpresasUsuario(saida.IdUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transferenciasProprias");
    }
}
