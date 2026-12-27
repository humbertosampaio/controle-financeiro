using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class EmpresaFactoryTests
{
    private static readonly AliasEmpresa AliasValido = (AliasEmpresa)"A.B.C. Serviços";

    [Theory, DomainAutoData]
    public void Criar_Quando_PrimeiraEmpresa_Deve_CriarNaColecao(Usuario usuario, Cnpj cnpj, TextoObrigatorio nome)
    {
        EmpresasUsuario empresasUsuario = new(usuario.Id, empresas: []);

        Result<Empresa, Erro> result = EmpresaFactory.Criar(usuario, empresasUsuario, cnpj, nome, [AliasValido]);

        Empresa empresa = result.Should().Succeed().Subject;
        empresa.IdUsuario.Should().Be(usuario.Id);
        empresa.Cnpj.Should().Be(cnpj);
        empresa.Nome.Should().Be(nome);
        empresa.Aliases.Should().Equal(AliasValido);
        empresa.Id.Value.Version.Should().Be(7);
        empresasUsuario.Should().Equal(empresa);
    }

    [Theory, EmpresaAutoData]
    public void Criar_Quando_OutraEmpresa_Deve_JuntarNaColecao(Usuario usuario, Empresa empresaExistente, Cnpj cnpj, TextoObrigatorio nome)
    {
        EmpresasUsuario empresasUsuario = empresaExistente.MontarEmpresasUsuario();

        Result<Empresa, Erro> result = EmpresaFactory.Criar(usuario, empresasUsuario, cnpj, nome, [AliasValido]);

        empresasUsuario.Should().Equal(empresaExistente, result.Should().Succeed().Subject);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_AliasesSoMudamNosSeparadores_Deve_GuardarOPrimeiro(Usuario usuario, Cnpj cnpj, TextoObrigatorio nome)
    {
        EmpresasUsuario empresasUsuario = new(usuario.Id, empresas: []);

        Result<Empresa, Erro> result = EmpresaFactory.Criar(
            usuario,
            empresasUsuario,
            cnpj,
            nome,
            [AliasValido, (AliasEmpresa)"ABC SERVICOS", (AliasEmpresa)"XYZ"]);

        result.Should().Succeed().Which.Aliases.Should().Equal(AliasValido, (AliasEmpresa)"XYZ");
    }

    [Theory]
    [InlineDomainAutoData("Fulano")]
    [InlineDomainAutoData("FICTICIO, FULANO")]
    [InlineDomainAutoData("FULANODASILVAFICTICIO")]
    public void Criar_Quando_AliasSoComONomeDoUsuario_Deve_RetornarFalha(
        string alias,
        ReaisPositivo rendaBruta,
        Cnpj cnpj,
        TextoObrigatorio nome)
    {
        Usuario usuario = Usuario.Criar((TextoObrigatorio)"Fulano da Silva Fictício", rendaBruta, descontosSalariais: []);
        EmpresasUsuario empresasUsuario = new(usuario.Id, empresas: []);

        Result<Empresa, Erro> result = EmpresaFactory.Criar(usuario, empresasUsuario, cnpj, nome, [AliasValido, (AliasEmpresa)alias]);

        result.Should().FailWith(ErroAliasNaoIdentificaEmpresa.Instancia);
        empresasUsuario.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SemAlias_Deve_LancarExcecao(Usuario usuario, Cnpj cnpj, TextoObrigatorio nome)
    {
        EmpresasUsuario empresasUsuario = new(usuario.Id, empresas: []);

        Action act = () => EmpresaFactory.Criar(usuario, empresasUsuario, cnpj, nome, aliases: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("aliases");
        empresasUsuario.Should().BeEmpty();
    }

    [Theory, EmpresaAutoData]
    public void Criar_Quando_FilialDeEmpresaCadastrada_Deve_RetornarFalha(Usuario usuario, Empresa empresaExistente, TextoObrigatorio nome)
    {
        EmpresasUsuario empresasUsuario = empresaExistente.MontarEmpresasUsuario();

        Result<Empresa, Erro> result = EmpresaFactory.Criar(usuario, empresasUsuario, empresaExistente.Cnpj.MontarFilial(), nome, [AliasValido]);

        result.Should().FailWith(ErroEmpresaJaCadastrada.Instancia);
        empresasUsuario.Should().Equal(empresaExistente);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_AliasDeOutraEmpresa_Deve_RetornarFalha(Usuario usuario, Cnpj cnpjExistente, Cnpj cnpj, TextoObrigatorio nome)
    {
        Empresa empresaExistente = usuario.CadastrarEmpresa(cnpjExistente, AliasValido);
        EmpresasUsuario empresasUsuario = empresaExistente.MontarEmpresasUsuario();

        Result<Empresa, Erro> result = EmpresaFactory.Criar(usuario, empresasUsuario, cnpj, nome, [(AliasEmpresa)"ABC SERVICOS"]);

        result.Should().Fail().Which.Should().BeOfType<ErroAliasEmpresaJaAtribuido>().Which.IdEmpresa.Should().Be(empresaExistente.Id);
        empresasUsuario.Should().Equal(empresaExistente);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_EmpresasDeOutroUsuario_Deve_LancarExcecao(Usuario usuario, Empresa empresaOutroUsuario, Cnpj cnpj, TextoObrigatorio nome)
    {
        Action act = () => EmpresaFactory.Criar(usuario, empresaOutroUsuario.MontarEmpresasUsuario(), cnpj, nome, [AliasValido]);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("empresasUsuario");
    }

    [Theory, EmpresaAutoData]
    public void Alterar_Quando_DadosNovos_Deve_SubstituirTudo(Usuario usuario, Empresa empresa, Cnpj cnpj, TextoObrigatorio nome)
    {
        UnitResult<Erro> result = EmpresaFactory.Alterar(
            usuario,
            empresa.MontarEmpresasUsuario(),
            empresa,
            cnpj,
            nome,
            [AliasValido]);

        result.Should().Succeed();
        empresa.Cnpj.Should().Be(cnpj);
        empresa.Nome.Should().Be(nome);
        empresa.Aliases.Should().Equal(AliasValido);
    }

    [Theory, EmpresaAutoData]
    public void Alterar_Quando_MesmosCnpjEAliases_Deve_ManterOsDois(Usuario usuario, Empresa empresa, TextoObrigatorio nome)
    {
        Cnpj cnpj = empresa.Cnpj;
        AliasEmpresa[] aliases = empresa.Aliases.ToArray();

        UnitResult<Erro> result = EmpresaFactory.Alterar(usuario, empresa.MontarEmpresasUsuario(), empresa, cnpj, nome, empresa.Aliases);

        result.Should().Succeed();
        empresa.Cnpj.Should().Be(cnpj);
        empresa.Aliases.Should().Equal(aliases);
    }

    [Theory, EmpresaAutoData]
    public void Alterar_Quando_CnpjDeOutraEmpresa_Deve_RetornarFalhaSemMudarNada(Usuario usuario, Empresa empresa, Empresa outraEmpresa, TextoObrigatorio nome)
    {
        Cnpj cnpjAnterior = empresa.Cnpj;

        UnitResult<Erro> result = EmpresaFactory.Alterar(
            usuario,
            empresa.MontarEmpresasUsuario(outraEmpresa),
            empresa,
            outraEmpresa.Cnpj,
            nome,
            [AliasValido]);

        result.Should().FailWith(ErroEmpresaJaCadastrada.Instancia);
        empresa.Cnpj.Should().Be(cnpjAnterior);
        empresa.Aliases.Should().NotContain(AliasValido);
    }

    [Theory, EmpresaAutoData]
    public void Alterar_Quando_AliasDeOutraEmpresa_Deve_RetornarFalha(Usuario usuario, Empresa empresa, Empresa outraEmpresa, TextoObrigatorio nome)
    {
        UnitResult<Erro> result = EmpresaFactory.Alterar(
            usuario,
            empresa.MontarEmpresasUsuario(outraEmpresa),
            empresa,
            empresa.Cnpj,
            nome,
            outraEmpresa.Aliases);

        result.Should().Fail().Which.Should().BeOfType<ErroAliasEmpresaJaAtribuido>().Which.IdEmpresa.Should().Be(outraEmpresa.Id);
    }

    [Theory, EmpresaAutoData]
    public void Alterar_Quando_AliasDoNomeDoUsuario_Deve_RetornarFalha(Usuario usuario, Empresa empresa, TextoObrigatorio nome)
    {
        UnitResult<Erro> result = EmpresaFactory.Alterar(
            usuario,
            empresa.MontarEmpresasUsuario(),
            empresa,
            empresa.Cnpj,
            nome,
            [(AliasEmpresa)usuario.Nome.Value]);

        result.Should().FailWith(ErroAliasNaoIdentificaEmpresa.Instancia);
    }

    [Theory, EmpresaAutoData]
    public void Alterar_Quando_EmpresaForaDaColecao_Deve_LancarExcecao(Usuario usuario, Empresa empresa, Empresa empresaForaColecao, TextoObrigatorio nome)
    {
        Action act = () => EmpresaFactory.Alterar(
            usuario,
            empresa.MontarEmpresasUsuario(),
            empresaForaColecao,
            empresaForaColecao.Cnpj,
            nome,
            [AliasValido]);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("empresa");
    }

    [Theory, DomainAutoData]
    public void Alterar_Quando_EmpresasDeOutroUsuario_Deve_LancarExcecao(Usuario usuario, Empresa empresaOutroUsuario, TextoObrigatorio nome)
    {
        Action act = () => EmpresaFactory.Alterar(
            usuario,
            empresaOutroUsuario.MontarEmpresasUsuario(),
            empresaOutroUsuario,
            empresaOutroUsuario.Cnpj,
            nome,
            [AliasValido]);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("empresasUsuario");
    }
}
