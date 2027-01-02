using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Documentos;
using ControleFinanceiro.Tests.Shared.Empresas;

namespace ControleFinanceiro.Domain.Tests.Empresas;

public sealed class EmpresasUsuarioTests
{
    [Theory, EmpresaAutoData]
    public void Construtor_Quando_EmpresasDiferentes_Deve_ReunirNaOrdem(IdUsuario idUsuario, Empresa primeiraEmpresa, Empresa segundaEmpresa)
    {
        EmpresasUsuario result = new(idUsuario, [primeiraEmpresa, segundaEmpresa]);

        result.Should().Equal(primeiraEmpresa, segundaEmpresa);
    }

    [Theory, DomainAutoData]
    public void Construtor_Quando_EmpresaDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, Empresa empresaOutroUsuario)
    {
        Action act = () => _ = new EmpresasUsuario(idUsuario, [empresaOutroUsuario]);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("empresas")
            .WithMessage("A lista traz um item de outro usuário.*");
    }

    [Theory, DomainAutoData]
    public void Construtor_Quando_RaizCnpjEAliasRepetidos_Deve_AceitarAsDuas(Usuario usuario, Cnpj cnpj)
    {
        Empresa matriz = usuario.CadastrarEmpresa(cnpj, (AliasEmpresa)"A.B.C.");
        Empresa filial = usuario.CadastrarEmpresa(cnpj.MontarFilial(), (AliasEmpresa)"ABC");

        EmpresasUsuario result = new(usuario.Id, [matriz, filial]);

        result.Should().Equal(matriz, filial);
    }

    [Theory, DomainAutoData]
    public void ConferirDono_Quando_OutroUsuario_Deve_LancarExcecao(Empresa empresa, IdUsuario idOutroUsuario)
    {
        EmpresasUsuario sut = empresa.MontarEmpresasUsuario();

        Action act = () => sut.ConferirDono(idOutroUsuario, nomeParametro: "empresasUsuario");

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("empresasUsuario");
    }

    [Theory, EmpresaAutoData]
    public void Obter_Quando_EmpresaNaColecao_Deve_DevolverAEmpresa(Empresa primeiraEmpresa, Empresa segundaEmpresa)
    {
        EmpresasUsuario sut = primeiraEmpresa.MontarEmpresasUsuario(segundaEmpresa);

        sut.Obter(segundaEmpresa.Id).Should().HaveValue(segundaEmpresa);
    }

    [Theory, DomainAutoData]
    public void Obter_Quando_EmpresaForaDaColecao_Deve_FicarVazio(Empresa empresa, IdEmpresa idOutraEmpresa)
    {
        EmpresasUsuario sut = empresa.MontarEmpresasUsuario();

        sut.Obter(idOutraEmpresa).Should().HaveNoValue();
    }

    [Theory, EmpresaAutoData]
    public void Indexador_Quando_EmpresaNaColecao_Deve_DevolverAEmpresa(Empresa primeiraEmpresa, Empresa segundaEmpresa)
    {
        EmpresasUsuario sut = primeiraEmpresa.MontarEmpresasUsuario(segundaEmpresa);

        sut[segundaEmpresa.Id].Should().Be(segundaEmpresa);
    }

    [Theory, DomainAutoData]
    public void Indexador_Quando_EmpresaForaDaColecao_Deve_LancarExcecao(Empresa empresa, IdEmpresa idOutraEmpresa)
    {
        EmpresasUsuario sut = empresa.MontarEmpresasUsuario();

        Action act = () => _ = sut[idOutraEmpresa];

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("id")
            .WithMessage("O agregado não está na coleção.*");
    }
}
