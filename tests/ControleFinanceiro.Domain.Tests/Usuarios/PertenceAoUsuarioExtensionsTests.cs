using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

namespace ControleFinanceiro.Domain.Tests.Usuarios;

public sealed class PertenceAoUsuarioExtensionsTests
{
    [Theory, DomainAutoData]
    public void ConferirDono_Quando_AgregadoDoUsuario_Deve_NaoLancar(Cartao cartao)
    {
        Action act = () => cartao.ConferirDono(cartao.IdUsuario, nameof(cartao));

        act.Should().NotThrow();
    }

    [Theory, DomainAutoData]
    public void ConferirDono_Quando_AgregadoDeOutroUsuario_Deve_LancarExcecao(Cartao cartao, IdUsuario outroUsuario)
    {
        Action act = () => cartao.ConferirDono(outroUsuario, nameof(cartao));

        act.Should()
            .ThrowExactly<ArgumentException>()
            .WithMessage("O agregado é de outro usuário.*")
            .WithParameterName(nameof(cartao));
    }

    [Theory, DomainAutoData]
    public void ConferirDono_Quando_ListaVazia_Deve_NaoLancar(IdUsuario idUsuario)
    {
        Cartao[] cartoes = [];

        Action act = () => cartoes.ConferirDono(idUsuario, nameof(cartoes));

        act.Should().NotThrow();
    }

    [Theory, DomainAutoData]
    public void ConferirDono_Quando_ListaDoUsuario_Deve_NaoLancar([Frozen] IdUsuario idUsuario, Cartao[] cartoes)
    {
        Action act = () => cartoes.ConferirDono(idUsuario, nameof(cartoes));

        act.Should().NotThrow();
    }

    [Theory, DomainAutoData]
    public void ConferirDono_Quando_ListaComItemDeOutroUsuario_Deve_LancarExcecao(
        Cartao cartaoUsuario,
        Cartao cartaoOutroUsuario)
    {
        Cartao[] cartoes = [cartaoUsuario, cartaoOutroUsuario];

        Action act = () => cartoes.ConferirDono(cartaoUsuario.IdUsuario, nameof(cartoes));

        act.Should()
            .ThrowExactly<ArgumentException>()
            .WithMessage("A lista traz um item de outro usuário.*")
            .WithParameterName(nameof(cartoes));
    }
}
