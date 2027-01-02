using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Empresas;
using ControleFinanceiro.Tests.Shared.Transacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class DevolucaoAporteServiceTests
{
    [Theory, EmpresaAutoData]
    public void Registrar_Quando_EntradaDaEmpresa_Deve_MarcarApenasNela(
        Empresa empresa,
        Empresa outraEmpresa,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        TransacaoConta entrada = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoEntrada());

        UnitResult<Erro> result = DevolucaoAporteService.Registrar(outraEmpresa.MontarEmpresasUsuario(empresa), entrada);

        result.Should().Succeed();
        empresa.DevolucoesAporte.Should().Equal((DevolucaoAporte)entrada.Id);
        outraEmpresa.DevolucoesAporte.Should().BeEmpty();
    }

    [Theory, EmpresaAutoData]
    public void Registrar_Quando_JaMarcada_Deve_ManterUmaMarca(Empresa empresa, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta entrada = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoEntrada());
        DevolucaoAporteService.Registrar(empresa.MontarEmpresasUsuario(), entrada).Should().Succeed();

        UnitResult<Erro> result = DevolucaoAporteService.Registrar(empresa.MontarEmpresasUsuario(), entrada);

        result.Should().Succeed();
        empresa.DevolucoesAporte.Should().Equal((DevolucaoAporte)entrada.Id);
    }

    [Theory, EmpresaAutoData]
    public void Registrar_Quando_SaidaDaEmpresa_Deve_RetornarFalha(Empresa empresa, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta saida = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoSaida());

        ConferirRecusa(empresa, saida);
    }

    [Theory, EmpresaAutoData]
    public void Registrar_Quando_ValorZero_Deve_RetornarFalha(Empresa empresa, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        LancamentoConta linhaValorZero = empresa.MontarLinhaComCnpj(linha).NaContaComValor(linha.Data, valor: 0m);

        ConferirRecusa(empresa, transacoes.DaConta(linhaValorZero));
    }

    [Theory, EmpresaAutoData]
    public void Registrar_Quando_EntradaSemEmpresa_Deve_RetornarFalha(Empresa empresa, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta entrada = transacoes.DaConta(linha.SemCategoria().ComoEntrada());

        ConferirRecusa(empresa, entrada);
    }

    [Theory, EmpresaAutoData]
    public void Registrar_Quando_EntradaNoCartao_Deve_RetornarFalha(
        Empresa empresa,
        Cartao cartao,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        TransacaoCartao entrada = transacoes.DoCartao(cartao, empresa.MontarLinhaComCnpj(linha).ComoEntrada());

        ConferirRecusa(empresa, entrada);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Registrar_Quando_EmpresasDeOutroUsuario_Deve_LancarExcecao(TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta entrada = transacoes.DaConta(linha.SemCategoria().ComoEntrada());
        EmpresasUsuario empresasOutroUsuario = new(IdUsuario.FromNewVersion7Guid(), empresas: []);

        Action act = () => DevolucaoAporteService.Registrar(empresasOutroUsuario, entrada);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("empresasUsuario");
    }

    [Theory, EmpresaAutoData]
    public void Desfazer_Quando_Marcada_Deve_TirarApenasAMarcaDela(
        Empresa empresa,
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        LancamentoConta outraLinha)
    {
        TransacaoConta entrada = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoEntrada());
        TransacaoConta outraEntrada = transacoes.DaConta(empresa.MontarLinhaComCnpj(outraLinha).ComoEntrada());
        DevolucaoAporteService.Registrar(empresa.MontarEmpresasUsuario(), entrada).Should().Succeed();
        DevolucaoAporteService.Registrar(empresa.MontarEmpresasUsuario(), outraEntrada).Should().Succeed();

        DevolucaoAporteService.Desfazer(empresa.MontarEmpresasUsuario(), entrada);

        empresa.DevolucoesAporte.Should().Equal((DevolucaoAporte)outraEntrada.Id);
    }

    [Theory, EmpresaAutoData]
    public void Desfazer_Quando_SemMarca_Deve_NaoMudarNada(Empresa empresa, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta entrada = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoEntrada());

        DevolucaoAporteService.Desfazer(empresa.MontarEmpresasUsuario(), entrada);

        empresa.DevolucoesAporte.Should().BeEmpty();
    }

    [Theory, EmpresaAutoData]
    public void Desfazer_Quando_EntradaMudouDeEmpresa_Deve_TirarAMarcaDasDuas(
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
        DevolucaoAporteService.Registrar(empresasUsuario, entrada).Should().Succeed();

        DevolucaoAporteService.Desfazer(empresasUsuario, entrada);

        empresaAnterior.DevolucoesAporte.Should().BeEmpty();
        empresaAtual.DevolucoesAporte.Should().BeEmpty();
    }

    [Theory, EmpresaAutoData]
    public void Desfazer_Quando_EntradaDeixouDeSerDaEmpresa_Deve_TirarAMarca(
        Usuario usuario,
        Empresa empresa,
        Cnpj cnpjNovo,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        EmpresasUsuario empresasUsuario = empresa.MontarEmpresasUsuario();
        TransacaoConta entrada = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoEntrada());
        DevolucaoAporteService.Registrar(empresasUsuario, entrada).Should().Succeed();
        empresasUsuario.AlterarCnpj(usuario, empresa, cnpjNovo);

        DevolucaoAporteService.Desfazer(empresasUsuario, entrada);

        empresa.DevolucoesAporte.Should().BeEmpty();
    }

    [Theory, UsuarioUnicoAutoData]
    public void Desfazer_Quando_EmpresasDeOutroUsuario_Deve_LancarExcecao(TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta entrada = transacoes.DaConta(linha.SemCategoria().ComoEntrada());
        EmpresasUsuario empresasOutroUsuario = new(IdUsuario.FromNewVersion7Guid(), empresas: []);

        Action act = () => DevolucaoAporteService.Desfazer(empresasOutroUsuario, entrada);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("empresasUsuario");
    }

    private static void ConferirRecusa(Empresa empresa, Transacao transacao)
    {
        UnitResult<Erro> result = DevolucaoAporteService.Registrar(empresa.MontarEmpresasUsuario(), transacao);

        result.Should().FailWith(ErroTransacaoNaoEhEntradaEmpresa.Instancia);
        empresa.DevolucoesAporte.Should().BeEmpty();
    }
}
