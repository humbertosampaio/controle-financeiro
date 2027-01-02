using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Documentos;
using ControleFinanceiro.Tests.Shared.Empresas;
using ControleFinanceiro.Tests.Shared.Transacoes;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class ReconhecimentoEmpresaServiceTests
{
    [Theory, EmpresaAutoData]
    public void Reconhecer_Quando_AliasNaDescricao_Deve_DevolverAEmpresa(
        Usuario usuario,
        Cnpj cnpj,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        Empresa empresa = usuario.CadastrarEmpresa(cnpj, (AliasEmpresa)"ABC Serviços");
        TransacaoConta saida = transacoes.SaidaDaConta(linha, "PIX ENVIADO A.B.C. SERVICOS LTDA", contraparte: null);

        ReconhecimentoEmpresaService.Reconhecer(saida, empresa.MontarEmpresasUsuario()).Should().HaveValue(empresa);
    }

    [Theory, EmpresaAutoData]
    public void Reconhecer_Quando_AliasNaContraparte_Deve_DevolverAEmpresa(
        Usuario usuario,
        Cnpj cnpj,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        Empresa empresa = usuario.CadastrarEmpresa(cnpj, (AliasEmpresa)"A.B.C.");
        TransacaoConta saida = transacoes.SaidaDaConta(linha, "PIX ENVIADO", "ABC");

        ReconhecimentoEmpresaService.Reconhecer(saida, empresa.MontarEmpresasUsuario()).Should().HaveValue(empresa);
    }

    [Theory, EmpresaAutoData]
    public void Reconhecer_Quando_CnpjDaFilialNoTexto_Deve_DevolverAEmpresa(Empresa empresa, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta saida = transacoes.SaidaDaConta(linha, "PIX ENVIADO", empresa.Cnpj.MontarFilial());

        ReconhecimentoEmpresaService.Reconhecer(saida, empresa.MontarEmpresasUsuario()).Should().HaveValue(empresa);
    }

    [Theory, EmpresaAutoData]
    public void Reconhecer_Quando_Entrada_Deve_DevolverAEmpresa(Empresa empresa, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta entrada = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoEntrada());

        ReconhecimentoEmpresaService.Reconhecer(entrada, empresa.MontarEmpresasUsuario()).Should().HaveValue(empresa);
    }

    [Theory, EmpresaAutoData]
    public void Reconhecer_Quando_TextoSemEmpresa_Deve_FicarVazio(Empresa empresa, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta saida = transacoes.SaidaDaConta(linha, $"PIX ENVIADO {empresa.RazaoSocial}", "LOJA FICTICIA");

        ReconhecimentoEmpresaService.Reconhecer(saida, empresa.MontarEmpresasUsuario()).Should().HaveNoValue();
    }

    [Theory, EmpresaAutoData]
    public void Reconhecer_Quando_CompraNoCartao_Deve_FicarVazio(
        Empresa empresa,
        Cartao cartao,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        TransacaoCartao compra = transacoes.DoCartao(cartao, empresa.MontarLinhaComCnpj(linha).ComoSaida());

        ReconhecimentoEmpresaService.Reconhecer(compra, empresa.MontarEmpresasUsuario()).Should().HaveNoValue();
    }

    [Theory, EmpresaAutoData]
    public void Reconhecer_Quando_CnpjDeUmaEAliasMaisLongoDeOutra_Deve_VencerADoCnpj(
        Usuario usuario,
        Cnpj cnpjEmpresaAlias,
        Empresa empresaCnpj,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        Empresa empresaAlias = usuario.CadastrarEmpresa(cnpjEmpresaAlias, (AliasEmpresa)"ABC Serviços");
        TransacaoConta saida = transacoes.SaidaDaConta(linha, "PIX ENVIADO ABC SERVICOS", empresaCnpj.Cnpj);

        ReconhecimentoEmpresaService.Reconhecer(saida, empresaAlias.MontarEmpresasUsuario(empresaCnpj)).Should().HaveValue(empresaCnpj);
    }

    [Theory, EmpresaAutoData]
    public void Reconhecer_Quando_CnpjsDeDuas_Deve_VencerACadastradaPrimeiro(
        Empresa primeiraEmpresa,
        Empresa segundaEmpresa,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        TransacaoConta saida = transacoes.SaidaDaConta(linha, $"PIX ENVIADO {segundaEmpresa.Cnpj}", primeiraEmpresa.Cnpj);

        ReconhecimentoEmpresaService.Reconhecer(saida, primeiraEmpresa.MontarEmpresasUsuario(segundaEmpresa)).Should().HaveValue(primeiraEmpresa);
    }

    [Theory, EmpresaAutoData]
    public void Reconhecer_Quando_DocumentoNoMeioDoAlias_Deve_DevolverAEmpresa(
        Usuario usuario,
        Cnpj cnpj,
        Cpf cpfNoTexto,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        Empresa empresa = usuario.CadastrarEmpresa(cnpj, (AliasEmpresa)"ABC Serviços");
        TransacaoConta saida = transacoes.SaidaDaConta(linha, $"PIX ENVIADO ABC {cpfNoTexto} SERVICOS", contraparte: null);

        ReconhecimentoEmpresaService.Reconhecer(saida, empresa.MontarEmpresasUsuario()).Should().HaveValue(empresa);
    }

    [Theory, EmpresaAutoData]
    public void Reconhecer_Quando_AliasesDeDuas_Deve_VencerADoAliasMaisLongo(
        Usuario usuario,
        Cnpj cnpjAliasCurto,
        Cnpj cnpjAliasLongo,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        // O alias curto é o maior quando se contam os separadores.
        Empresa empresaAliasCurto = usuario.CadastrarEmpresa(cnpjAliasCurto, (AliasEmpresa)"A. - B. - C.");
        Empresa empresaAliasLongo = usuario.CadastrarEmpresa(cnpjAliasLongo, (AliasEmpresa)"ABC Tec");
        TransacaoConta saida = transacoes.SaidaDaConta(linha, "PIX ENVIADO ABC TEC", contraparte: null);

        ReconhecimentoEmpresaService
            .Reconhecer(saida, empresaAliasCurto.MontarEmpresasUsuario(empresaAliasLongo))
            .Should().HaveValue(empresaAliasLongo);
    }

    [Theory, EmpresaAutoData]
    public void Reconhecer_Quando_AliasesDoMesmoTamanho_Deve_VencerACadastradaPrimeiro(
        Usuario usuario,
        Cnpj cnpjPrimeira,
        Cnpj cnpjSegunda,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        Empresa primeiraEmpresa = usuario.CadastrarEmpresa(cnpjPrimeira, (AliasEmpresa)"XYZ");
        Empresa segundaEmpresa = usuario.CadastrarEmpresa(cnpjSegunda, (AliasEmpresa)"ABC");
        TransacaoConta saida = transacoes.SaidaDaConta(linha, "PIX ENVIADO ABC XYZ", contraparte: null);

        ReconhecimentoEmpresaService.Reconhecer(saida, primeiraEmpresa.MontarEmpresasUsuario(segundaEmpresa)).Should().HaveValue(primeiraEmpresa);
    }

    [Theory, UsuarioUnicoAutoData]
    public void Reconhecer_Quando_EmpresasDeOutroUsuario_Deve_LancarExcecao(
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        IdUsuario idOutroUsuario = IdUsuario.FromNewVersion7Guid();
        TransacaoConta transacao = transacoes.DaConta(linha.SemCategoria());

        Action act = () => ReconhecimentoEmpresaService.Reconhecer(transacao, new EmpresasUsuario(idOutroUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("empresasUsuario");
    }

    [Theory, EmpresaAutoData]
    public void ReconhecerAporte_Quando_Saida_Deve_DevolverAEmpresa(Empresa empresa, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta saida = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoSaida());

        ReconhecimentoEmpresaService.ReconhecerAporte(saida, empresa.MontarEmpresasUsuario()).Should().HaveValue(empresa);
    }

    [Theory, EmpresaAutoData]
    public void ReconhecerAporte_Quando_Entrada_Deve_FicarVazio(Empresa empresa, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta entrada = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoEntrada());

        ReconhecimentoEmpresaService.ReconhecerAporte(entrada, empresa.MontarEmpresasUsuario()).Should().HaveNoValue();
    }
}
