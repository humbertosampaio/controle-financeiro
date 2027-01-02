using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Documentos;
using ControleFinanceiro.Tests.Shared.Empresas;
using ControleFinanceiro.Tests.Shared.Transacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class EmpresaFactoryTests
{
    private static readonly AliasEmpresa AliasValido = (AliasEmpresa)"A.B.C. Serviços";

    [Theory, DomainAutoData]
    public void Criar_Quando_PrimeiraEmpresa_Deve_CriarNaColecao(Usuario usuario, Cnpj cnpj, TextoObrigatorio razaoSocial)
    {
        EmpresasUsuario empresasUsuario = new(usuario.Id, empresas: []);

        Result<Empresa, Erro> result = EmpresaFactory.Criar(usuario, empresasUsuario, cnpj, razaoSocial, [AliasValido]);

        Empresa empresa = result.Should().Succeed().Subject;
        empresa.IdUsuario.Should().Be(usuario.Id);
        empresa.Cnpj.Should().Be(cnpj);
        empresa.RazaoSocial.Should().Be(razaoSocial);
        empresa.Aliases.Should().Equal(AliasValido);
        empresa.Id.Value.Version.Should().Be(7);
        empresasUsuario.Should().Equal(empresa);
    }

    [Theory, EmpresaAutoData]
    public void Criar_Quando_OutraEmpresa_Deve_JuntarNaColecao(Usuario usuario, Empresa empresaExistente, Cnpj cnpj, TextoObrigatorio razaoSocial)
    {
        EmpresasUsuario empresasUsuario = empresaExistente.MontarEmpresasUsuario();

        Result<Empresa, Erro> result = EmpresaFactory.Criar(usuario, empresasUsuario, cnpj, razaoSocial, [AliasValido]);

        empresasUsuario.Should().Equal(empresaExistente, result.Should().Succeed().Subject);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_AliasesSoMudamNosSeparadores_Deve_GuardarOPrimeiro(Usuario usuario, Cnpj cnpj, TextoObrigatorio razaoSocial)
    {
        EmpresasUsuario empresasUsuario = new(usuario.Id, empresas: []);

        Result<Empresa, Erro> result = EmpresaFactory.Criar(
            usuario,
            empresasUsuario,
            cnpj,
            razaoSocial,
            [AliasValido, (AliasEmpresa)"ABC SERVICOS", (AliasEmpresa)"XYZ"]);

        result.Should().Succeed().Which.Aliases.Should().Equal(AliasValido, (AliasEmpresa)"XYZ");
    }

    [Theory]
    [InlineDomainAutoData("Fulano")]
    [InlineDomainAutoData("FICTICIO, FULANO")]
    [InlineDomainAutoData("FULANODASILVAFICTICIO")]
    public void Criar_Quando_AliasSoComONomeDoUsuario_Deve_RetornarFalha(
        string alias,
        ReaisNaoNegativo rendaBruta,
        Cnpj cnpj,
        TextoObrigatorio razaoSocial)
    {
        Usuario usuario = Usuario.Criar((TextoObrigatorio)"Fulano da Silva Fictício", rendaBruta, descontosSalariais: []);
        EmpresasUsuario empresasUsuario = new(usuario.Id, empresas: []);

        Result<Empresa, Erro> result = EmpresaFactory.Criar(usuario, empresasUsuario, cnpj, razaoSocial, [AliasValido, (AliasEmpresa)alias]);

        result.Should().FailWith(ErroAliasNaoIdentificaEmpresa.Instancia);
        empresasUsuario.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SemAlias_Deve_LancarExcecao(Usuario usuario, Cnpj cnpj, TextoObrigatorio razaoSocial)
    {
        EmpresasUsuario empresasUsuario = new(usuario.Id, empresas: []);

        Action act = () => EmpresaFactory.Criar(usuario, empresasUsuario, cnpj, razaoSocial, aliases: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("aliases");
        empresasUsuario.Should().BeEmpty();
    }

    [Theory, EmpresaAutoData]
    public void Criar_Quando_FilialDeEmpresaCadastrada_Deve_RetornarFalha(Usuario usuario, Empresa empresaExistente, TextoObrigatorio razaoSocial)
    {
        EmpresasUsuario empresasUsuario = empresaExistente.MontarEmpresasUsuario();

        Result<Empresa, Erro> result = EmpresaFactory.Criar(usuario, empresasUsuario, empresaExistente.Cnpj.MontarFilial(), razaoSocial, [AliasValido]);

        result.Should().FailWith(ErroEmpresaJaCadastrada.Instancia);
        empresasUsuario.Should().Equal(empresaExistente);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_AliasDeOutraEmpresa_Deve_RetornarFalha(Usuario usuario, Cnpj cnpjExistente, Cnpj cnpj, TextoObrigatorio razaoSocial)
    {
        Empresa empresaExistente = usuario.CadastrarEmpresa(cnpjExistente, AliasValido);
        EmpresasUsuario empresasUsuario = empresaExistente.MontarEmpresasUsuario();

        Result<Empresa, Erro> result = EmpresaFactory.Criar(usuario, empresasUsuario, cnpj, razaoSocial, [(AliasEmpresa)"ABC SERVICOS"]);

        result.Should().Fail().Which.Should().BeOfType<ErroAliasEmpresaJaAtribuido>().Which.IdEmpresa.Should().Be(empresaExistente.Id);
        empresasUsuario.Should().Equal(empresaExistente);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_EmpresasDeOutroUsuario_Deve_LancarExcecao(Usuario usuario, Empresa empresaOutroUsuario, Cnpj cnpj, TextoObrigatorio razaoSocial)
    {
        Action act = () => EmpresaFactory.Criar(usuario, empresaOutroUsuario.MontarEmpresasUsuario(), cnpj, razaoSocial, [AliasValido]);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("empresasUsuario");
    }

    [Theory, EmpresaAutoData]
    public void Alterar_Quando_DadosNovos_Deve_SubstituirTudo(Usuario usuario, Empresa empresa, Cnpj cnpj, TextoObrigatorio razaoSocial)
    {
        UnitResult<Erro> result = EmpresaFactory.Alterar(
            usuario,
            empresa.MontarEmpresasUsuario(),
            empresa,
            cnpj,
            razaoSocial,
            [AliasValido]);

        result.Should().Succeed();
        empresa.Cnpj.Should().Be(cnpj);
        empresa.RazaoSocial.Should().Be(razaoSocial);
        empresa.Aliases.Should().Equal(AliasValido);
    }

    [Theory, EmpresaAutoData]
    public void Alterar_Quando_TemDevolucaoAporte_Deve_PreservarAMarca(
        Usuario usuario,
        Empresa empresa,
        Cnpj cnpj,
        TextoObrigatorio razaoSocial,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        TransacaoConta entrada = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoEntrada());
        DevolucaoAporteService.Registrar(empresa.MontarEmpresasUsuario(), entrada).Should().Succeed();

        UnitResult<Erro> result = EmpresaFactory.Alterar(
            usuario,
            empresa.MontarEmpresasUsuario(),
            empresa,
            cnpj,
            razaoSocial,
            [AliasValido]);

        result.Should().Succeed();
        empresa.DevolucoesAporte.Should().Equal((DevolucaoAporte)entrada.Id);
    }

    [Theory, EmpresaAutoData]
    public void Alterar_Quando_MesmosCnpjEAliases_Deve_ManterOsDois(Usuario usuario, Empresa empresa, TextoObrigatorio razaoSocial)
    {
        Cnpj cnpj = empresa.Cnpj;
        AliasEmpresa[] aliases = empresa.Aliases.ToArray();

        UnitResult<Erro> result = EmpresaFactory.Alterar(usuario, empresa.MontarEmpresasUsuario(), empresa, cnpj, razaoSocial, empresa.Aliases);

        result.Should().Succeed();
        empresa.Cnpj.Should().Be(cnpj);
        empresa.Aliases.Should().Equal(aliases);
    }

    [Theory, EmpresaAutoData]
    public void Alterar_Quando_CnpjDeOutraEmpresa_Deve_RetornarFalhaSemMudarNada(Usuario usuario, Empresa empresa, Empresa outraEmpresa, TextoObrigatorio razaoSocial)
    {
        Cnpj cnpjAnterior = empresa.Cnpj;

        UnitResult<Erro> result = EmpresaFactory.Alterar(
            usuario,
            empresa.MontarEmpresasUsuario(outraEmpresa),
            empresa,
            outraEmpresa.Cnpj,
            razaoSocial,
            [AliasValido]);

        result.Should().FailWith(ErroEmpresaJaCadastrada.Instancia);
        empresa.Cnpj.Should().Be(cnpjAnterior);
        empresa.Aliases.Should().NotContain(AliasValido);
    }

    [Theory, EmpresaAutoData]
    public void Alterar_Quando_AliasDeOutraEmpresa_Deve_RetornarFalha(Usuario usuario, Empresa empresa, Empresa outraEmpresa, TextoObrigatorio razaoSocial)
    {
        UnitResult<Erro> result = EmpresaFactory.Alterar(
            usuario,
            empresa.MontarEmpresasUsuario(outraEmpresa),
            empresa,
            empresa.Cnpj,
            razaoSocial,
            outraEmpresa.Aliases);

        result.Should().Fail().Which.Should().BeOfType<ErroAliasEmpresaJaAtribuido>().Which.IdEmpresa.Should().Be(outraEmpresa.Id);
    }

    [Theory, EmpresaAutoData]
    public void Alterar_Quando_AliasDoNomeDoUsuario_Deve_RetornarFalha(Usuario usuario, Empresa empresa, TextoObrigatorio razaoSocial)
    {
        UnitResult<Erro> result = EmpresaFactory.Alterar(
            usuario,
            empresa.MontarEmpresasUsuario(),
            empresa,
            empresa.Cnpj,
            razaoSocial,
            [(AliasEmpresa)usuario.Nome.Value]);

        result.Should().FailWith(ErroAliasNaoIdentificaEmpresa.Instancia);
    }

    [Theory, EmpresaAutoData]
    public void Alterar_Quando_EmpresaForaDaColecao_Deve_LancarExcecao(Usuario usuario, Empresa empresa, Empresa empresaForaColecao, TextoObrigatorio razaoSocial)
    {
        Action act = () => EmpresaFactory.Alterar(
            usuario,
            empresa.MontarEmpresasUsuario(),
            empresaForaColecao,
            empresaForaColecao.Cnpj,
            razaoSocial,
            [AliasValido]);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("empresa");
    }

    [Theory, DomainAutoData]
    public void Alterar_Quando_EmpresasDeOutroUsuario_Deve_LancarExcecao(Usuario usuario, Empresa empresaOutroUsuario, TextoObrigatorio razaoSocial)
    {
        Action act = () => EmpresaFactory.Alterar(
            usuario,
            empresaOutroUsuario.MontarEmpresasUsuario(),
            empresaOutroUsuario,
            empresaOutroUsuario.Cnpj,
            razaoSocial,
            [AliasValido]);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("empresasUsuario");
    }
}
