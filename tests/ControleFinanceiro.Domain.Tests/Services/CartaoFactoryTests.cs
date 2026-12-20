using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class CartaoFactoryTests
{
    [Theory, DomainAutoData]
    public void Criar_Quando_PrimeiroCartao_Deve_CriarOCartaoDoUsuario(
        IdUsuario idUsuario,
        Banco banco,
        SufixoCartao sufixo,
        CicloFatura cicloFatura,
        PapelCartao papel)
    {
        Result<Cartao, Erro> result = CartaoFactory.Criar(idUsuario, cartoesDoUsuario: [], banco, sufixo, cicloFatura, papel);

        Cartao cartao = result.Should().Succeed().Subject;
        cartao.IdUsuario.Should().Be(idUsuario);
        cartao.Banco.Should().Be(banco);
        cartao.Sufixo.Should().Be(sufixo);
        cartao.CicloFatura.Should().Be(cicloFatura);
        cartao.OrigemCicloFatura.Should().Be(OrigemCicloFatura.Usuario);
        cartao.Papel.Should().Be(papel);
        cartao.OrigemPapel.Should().Be(OrigemPapelCartao.Usuario);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SufixoRepetidoNoMesmoBanco_Deve_RetornarFalha(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Banco banco,
        [Frozen] SufixoCartao sufixo,
        Cartao existente,
        CicloFatura cicloFatura,
        PapelCartao papel)
    {
        Result<Cartao, Erro> result = CartaoFactory.Criar(idUsuario, [existente], banco, sufixo, cicloFatura, papel);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroCartaoJaCadastrado>()
            .Which.Descricao.Should().Be($"O usuário já tem um cartão {banco.Name} com final {sufixo}.");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_MesmoSufixoEmOutroBanco_Deve_CriarOCartao(
        [Frozen] IdUsuario idUsuario,
        [Frozen] SufixoCartao sufixo,
        Cartao existente,
        CicloFatura cicloFatura,
        PapelCartao papel)
    {
        Banco outroBanco = Banco.List.First(b => b != existente.Banco);

        Result<Cartao, Erro> result = CartaoFactory.Criar(idUsuario, [existente], outroBanco, sufixo, cicloFatura, papel);

        result.Should().Succeed().Which.Banco.Should().Be(outroBanco);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_MesmoBancoESufixoDeOutroUsuario_Deve_CriarUmCartaoNovo(
        IdUsuario idUsuario,
        [Frozen] Banco banco,
        [Frozen] SufixoCartao sufixo,
        Cartao cartaoDeOutroUsuario,
        CicloFatura cicloFatura,
        PapelCartao papel)
    {
        Result<Cartao, Erro> result = CartaoFactory.Criar(idUsuario, cartoesDoUsuario: [], banco, sufixo, cicloFatura, papel);

        Cartao cartao = result.Should().Succeed().Subject;
        cartao.Id.Should().NotBe(cartaoDeOutroUsuario.Id);
        cartao.IdUsuario.Should().Be(idUsuario);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_ListaComCartaoDeOutroUsuario_Deve_LancarExcecao(
        IdUsuario idUsuario,
        Cartao cartaoDeOutroUsuario,
        Banco banco,
        SufixoCartao sufixo,
        CicloFatura cicloFatura,
        PapelCartao papel)
    {
        Action act = () => CartaoFactory.Criar(idUsuario, [cartaoDeOutroUsuario], banco, sufixo, cicloFatura, papel);

        act.Should().ThrowExactly<ArgumentException>();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_PrincipalNoBancoComPrincipalVigente_Deve_SubstituirOPrincipalVigente(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Banco banco,
        Cartao vigente,
        SufixoCartao sufixo,
        CicloFatura cicloFatura)
    {
        CartaoFactory.AlterarPapel([vigente], vigente, PapelCartao.Principal);

        Result<Cartao, Erro> result = CartaoFactory.Criar(idUsuario, [vigente], banco, sufixo, cicloFatura, PapelCartao.Principal);

        result.Should().Succeed().Which.Papel.Should().Be(PapelCartao.Principal);
        vigente.Papel.Should().Be(PapelCartao.Substituido);
        vigente.OrigemPapel.Should().Be(OrigemPapelCartao.Usuario);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_PrincipalEmOutroBanco_Deve_ManterOPrincipalDoOutroBanco(
        [Frozen] IdUsuario idUsuario,
        Cartao principalOutroBanco,
        SufixoCartao sufixo,
        CicloFatura cicloFatura)
    {
        CartaoFactory.AlterarPapel([principalOutroBanco], principalOutroBanco, PapelCartao.Principal);
        Banco banco = Banco.List.First(b => b != principalOutroBanco.Banco);

        CartaoFactory.Criar(idUsuario, [principalOutroBanco], banco, sufixo, cicloFatura, PapelCartao.Principal);

        principalOutroBanco.Papel.Should().Be(PapelCartao.Principal);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SufixoRepetidoEPrincipal_Deve_ManterOPrincipalVigente(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Banco banco,
        [Frozen] SufixoCartao sufixo,
        Cartao vigente,
        CicloFatura cicloFatura)
    {
        CartaoFactory.AlterarPapel([vigente], vigente, PapelCartao.Principal);

        CartaoFactory.Criar(idUsuario, [vigente], banco, sufixo, cicloFatura, PapelCartao.Principal);

        vigente.Papel.Should().Be(PapelCartao.Principal);
    }

    [Theory, DomainAutoData]
    public void AlterarPapel_Quando_Principal_Deve_SubstituirOPrincipalVigenteDoBanco(Cartao vigente, SufixoCartao sufixo)
    {
        Cartao cartao = vigente.OutroFinal(sufixo);
        CartaoFactory.AlterarPapel([vigente, cartao], vigente, PapelCartao.Principal);

        CartaoFactory.AlterarPapel([vigente, cartao], cartao, PapelCartao.Principal);

        cartao.Papel.Should().Be(PapelCartao.Principal);
        cartao.OrigemPapel.Should().Be(OrigemPapelCartao.Usuario);
        vigente.Papel.Should().Be(PapelCartao.Substituido);
    }

    [Theory, DomainAutoData]
    public void AlterarPapel_Quando_PrincipalVigenteViraPrincipal_Deve_ContinuarPrincipal(Cartao vigente)
    {
        CartaoFactory.AlterarPapel([vigente], vigente, PapelCartao.Principal);

        CartaoFactory.AlterarPapel([vigente], vigente, PapelCartao.Principal);

        vigente.Papel.Should().Be(PapelCartao.Principal);
    }

    [Theory, DomainAutoData]
    public void AlterarPapel_Quando_NaoPrincipal_Deve_ManterOPrincipalVigente(Cartao vigente, SufixoCartao sufixo)
    {
        Cartao cartao = vigente.OutroFinal(sufixo);
        CartaoFactory.AlterarPapel([vigente, cartao], vigente, PapelCartao.Principal);

        CartaoFactory.AlterarPapel([vigente, cartao], cartao, PapelCartao.Virtual);

        cartao.Papel.Should().Be(PapelCartao.Virtual);
        cartao.OrigemPapel.Should().Be(OrigemPapelCartao.Usuario);
        vigente.Papel.Should().Be(PapelCartao.Principal);
    }

    [Theory, DomainAutoData]
    public void AlterarPapel_Quando_ListaComCartaoDeOutroUsuario_Deve_LancarExcecao(
        Cartao cartao,
        Cartao cartaoDeOutroUsuario,
        PapelCartao papel)
    {
        Action act = () => CartaoFactory.AlterarPapel([cartaoDeOutroUsuario], cartao, papel);

        act.Should().ThrowExactly<ArgumentException>();
    }

    [Theory, DomainAutoData]
    public void ObterPrincipal_Quando_BancoComPrincipal_Deve_RetornarOPrincipal(Cartao vigente, SufixoCartao sufixo)
    {
        Cartao adicional = vigente.OutroFinal(sufixo);
        CartaoFactory.AlterarPapel([vigente, adicional], vigente, PapelCartao.Principal);

        Maybe<Cartao> result = CartaoFactory.ObterPrincipal(vigente.IdUsuario, [adicional, vigente], vigente.Banco);

        result.Should().HaveValue(vigente);
    }

    [Theory, DomainAutoData]
    public void ObterPrincipal_Quando_PrincipalSoEmOutroBanco_Deve_RetornarVazio(Cartao vigente)
    {
        CartaoFactory.AlterarPapel([vigente], vigente, PapelCartao.Principal);
        Banco outroBanco = Banco.List.First(banco => banco != vigente.Banco);

        Maybe<Cartao> result = CartaoFactory.ObterPrincipal(vigente.IdUsuario, [vigente], outroBanco);

        result.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void ObterPrincipal_Quando_ListaComCartaoDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, Cartao cartaoDeOutroUsuario)
    {
        Action act = () => CartaoFactory.ObterPrincipal(idUsuario, [cartaoDeOutroUsuario], cartaoDeOutroUsuario.Banco);

        act.Should().ThrowExactly<ArgumentException>();
    }

    [Theory, DomainAutoData]
    public void ObterDosFinais_Quando_FinaisComCartao_Deve_DevolverUmCartaoPorFinalNaOrdemDosFinais(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Banco banco,
        Cartao primeiro,
        Cartao segundo)
    {
        Result<IReadOnlyList<Cartao>, Erro> result = CartaoFactory.ObterDosFinais(
            idUsuario,
            [segundo, primeiro],
            banco,
            [primeiro.Sufixo, segundo.Sufixo, primeiro.Sufixo]);

        result.Should().Succeed().Which.Should().Equal(primeiro, segundo);
    }

    [Theory, DomainAutoData]
    public void ObterDosFinais_Quando_FinalSemCartao_Deve_RetornarFalha(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Banco banco,
        Cartao existente,
        SufixoCartao outroSufixo)
    {
        Result<IReadOnlyList<Cartao>, Erro> result = CartaoFactory.ObterDosFinais(idUsuario, [existente], banco, [existente.Sufixo, outroSufixo]);

        result.Should().Fail().Which.Should().BeSameAs(ErroCartoesNaoResolvidos.Instancia);
    }

    [Theory, DomainAutoData]
    public void ObterDosFinais_Quando_MesmoFinalEmOutroBanco_Deve_RetornarFalha(
        [Frozen] IdUsuario idUsuario,
        Cartao existente)
    {
        Banco outroBanco = Banco.List.First(b => b != existente.Banco);

        Result<IReadOnlyList<Cartao>, Erro> result = CartaoFactory.ObterDosFinais(idUsuario, [existente], outroBanco, [existente.Sufixo]);

        result.Should().Fail().Which.Should().BeSameAs(ErroCartoesNaoResolvidos.Instancia);
    }

    [Theory, DomainAutoData]
    public void ObterDosFinais_Quando_ListaComCartaoDeOutroUsuario_Deve_LancarExcecao(
        IdUsuario idUsuario,
        Cartao cartaoDeOutroUsuario)
    {
        Action act = () => CartaoFactory.ObterDosFinais(
            idUsuario,
            [cartaoDeOutroUsuario],
            cartaoDeOutroUsuario.Banco,
            [cartaoDeOutroUsuario.Sufixo]);

        act.Should().ThrowExactly<ArgumentException>();
    }

    [Theory, DomainAutoData]
    public void ObterDoFinal_Quando_CartaoDoFinalNoMesmoBanco_Deve_RetornarOCartao(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Banco banco,
        [Frozen] SufixoCartao sufixo,
        Cartao existente)
    {
        Maybe<Cartao> result = CartaoFactory.ObterDoFinal(idUsuario, [existente], banco, sufixo);

        result.Should().HaveValue(existente);
    }

    [Theory, DomainAutoData]
    public void ObterDoFinal_Quando_MesmoFinalEmOutroBanco_Deve_RetornarVazio(
        [Frozen] IdUsuario idUsuario,
        [Frozen] SufixoCartao sufixo,
        Cartao existente)
    {
        Banco outroBanco = Banco.List.First(b => b != existente.Banco);

        Maybe<Cartao> result = CartaoFactory.ObterDoFinal(idUsuario, [existente], outroBanco, sufixo);

        result.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void ObterDoFinal_Quando_ListaComCartaoDeOutroUsuario_Deve_LancarExcecao(
        IdUsuario idUsuario,
        Cartao cartaoDeOutroUsuario,
        Banco banco,
        SufixoCartao sufixo)
    {
        Action act = () => CartaoFactory.ObterDoFinal(idUsuario, [cartaoDeOutroUsuario], banco, sufixo);

        act.Should().ThrowExactly<ArgumentException>();
    }
}
