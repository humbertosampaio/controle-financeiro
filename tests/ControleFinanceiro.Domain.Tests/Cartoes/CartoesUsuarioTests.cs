using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Cartoes;

public sealed class CartoesUsuarioTests
{
    [Theory, DomainAutoData]
    public void Construtor_Quando_CartaoDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, Cartao cartaoOutroUsuario)
    {
        Action act = () => _ = new CartoesUsuario(idUsuario, [cartaoOutroUsuario]);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartoes");
    }

    [Theory, DomainAutoData]
    public void Construtor_Quando_BancoComDoisPrincipais_Deve_LancarExcecao(Cartao principal, SufixoCartao outroSufixo)
    {
        Cartao outroPrincipal = principal.OutroFinal(outroSufixo);
        principal.MontarCartoesUsuario().AlterarPapel(principal, PapelCartao.Principal);
        outroPrincipal.MontarCartoesUsuario().AlterarPapel(outroPrincipal, PapelCartao.Principal);

        Action act = () => _ = new CartoesUsuario(principal.IdUsuario, [principal, outroPrincipal]);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("cartoes")
            .WithMessage("Um banco tem mais de um cartão principal.*");
    }

    [Theory, DomainAutoData]
    public void Construtor_Quando_PrincipaisEmBancosDiferentes_Deve_ReunirOsCartoes(Cartao principal)
    {
        Cartao principalOutroBanco = principal.EmOutroBanco();
        principal.MontarCartoesUsuario().AlterarPapel(principal, PapelCartao.Principal);
        principalOutroBanco.MontarCartoesUsuario().AlterarPapel(principalOutroBanco, PapelCartao.Principal);

        CartoesUsuario result = new(principal.IdUsuario, [principal, principalOutroBanco]);

        result.Should().Equal(principal, principalOutroBanco);
    }

    [Theory, DomainAutoData]
    public void ConferirDono_Quando_OutroUsuario_Deve_LancarExcecao(Cartao cartao, IdUsuario outroUsuario)
    {
        CartoesUsuario sut = cartao.MontarCartoesUsuario();

        Action act = () => sut.ConferirDono(outroUsuario, "cartoesUsuario");

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartoesUsuario");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_PrimeiroCartao_Deve_CriarOCartaoDoUsuarioNaColecao(
        IdUsuario idUsuario,
        Banco banco,
        SufixoCartao sufixo,
        CicloFatura cicloFatura,
        PapelCartao papel)
    {
        CartoesUsuario sut = new(idUsuario, cartoes: []);

        Result<Cartao, Erro> result = sut.Criar(banco, sufixo, cicloFatura, papel);

        Cartao cartao = result.Should().Succeed().Subject;
        cartao.IdUsuario.Should().Be(idUsuario);
        cartao.Banco.Should().Be(banco);
        cartao.Sufixo.Should().Be(sufixo);
        cartao.CicloFatura.Should().Be(cicloFatura);
        cartao.OrigemCicloFatura.Should().Be(OrigemCicloFatura.Usuario);
        cartao.Papel.Should().Be(papel);
        cartao.OrigemPapel.Should().Be(OrigemPapelCartao.Usuario);
        sut.Should().Equal(cartao);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SufixoRepetidoNoMesmoBanco_Deve_RetornarFalha(
        [Frozen] Banco banco,
        [Frozen] SufixoCartao sufixo,
        Cartao existente,
        CicloFatura cicloFatura,
        PapelCartao papel)
    {
        CartoesUsuario sut = existente.MontarCartoesUsuario();

        Result<Cartao, Erro> result = sut.Criar(banco, sufixo, cicloFatura, papel);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroCartaoJaCadastrado>()
            .Which.Descricao.Should().Be($"O usuário já tem um cartão {banco.Name} com final {sufixo}.");
        sut.Should().Equal(existente);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_MesmoSufixoEmOutroBanco_Deve_CriarOCartao(
        [Frozen] SufixoCartao sufixo,
        Cartao existente,
        CicloFatura cicloFatura,
        PapelCartao papel)
    {
        Banco outroBanco = Banco.List.First(b => b != existente.Banco);

        Result<Cartao, Erro> result = existente.MontarCartoesUsuario().Criar(outroBanco, sufixo, cicloFatura, papel);

        result.Should().Succeed().Which.Banco.Should().Be(outroBanco);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_PrincipalNoBancoComPrincipalVigente_Deve_SubstituirOPrincipalVigente(
        [Frozen] Banco banco,
        Cartao vigente,
        SufixoCartao sufixo,
        CicloFatura cicloFatura)
    {
        CartoesUsuario sut = vigente.MontarCartoesUsuario();
        sut.AlterarPapel(vigente, PapelCartao.Principal);

        Result<Cartao, Erro> result = sut.Criar(banco, sufixo, cicloFatura, PapelCartao.Principal);

        result.Should().Succeed().Which.Papel.Should().Be(PapelCartao.Principal);
        vigente.Papel.Should().Be(PapelCartao.Substituido);
        vigente.OrigemPapel.Should().Be(OrigemPapelCartao.Usuario);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_PrincipalEmOutroBanco_Deve_ManterOPrincipalDoOutroBanco(
        Cartao principalOutroBanco,
        SufixoCartao sufixo,
        CicloFatura cicloFatura)
    {
        CartoesUsuario sut = principalOutroBanco.MontarCartoesUsuario();
        sut.AlterarPapel(principalOutroBanco, PapelCartao.Principal);
        Banco banco = Banco.List.First(b => b != principalOutroBanco.Banco);

        sut.Criar(banco, sufixo, cicloFatura, PapelCartao.Principal);

        principalOutroBanco.Papel.Should().Be(PapelCartao.Principal);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SufixoRepetidoEPrincipal_Deve_ManterOPrincipalVigente(
        [Frozen] Banco banco,
        [Frozen] SufixoCartao sufixo,
        Cartao vigente,
        CicloFatura cicloFatura)
    {
        CartoesUsuario sut = vigente.MontarCartoesUsuario();
        sut.AlterarPapel(vigente, PapelCartao.Principal);

        sut.Criar(banco, sufixo, cicloFatura, PapelCartao.Principal);

        vigente.Papel.Should().Be(PapelCartao.Principal);
    }

    [Theory, DomainAutoData]
    public void AlterarPapel_Quando_Principal_Deve_SubstituirOPrincipalVigenteDoBanco(Cartao vigente, SufixoCartao sufixo)
    {
        Cartao cartao = vigente.OutroFinal(sufixo);
        CartoesUsuario sut = vigente.MontarCartoesUsuario(cartao);
        sut.AlterarPapel(vigente, PapelCartao.Principal);

        sut.AlterarPapel(cartao, PapelCartao.Principal);

        cartao.Papel.Should().Be(PapelCartao.Principal);
        cartao.OrigemPapel.Should().Be(OrigemPapelCartao.Usuario);
        vigente.Papel.Should().Be(PapelCartao.Substituido);
    }

    [Theory, DomainAutoData]
    public void AlterarPapel_Quando_PrincipalVigenteViraPrincipal_Deve_ContinuarPrincipal(Cartao vigente)
    {
        CartoesUsuario sut = vigente.MontarCartoesUsuario();
        sut.AlterarPapel(vigente, PapelCartao.Principal);

        sut.AlterarPapel(vigente, PapelCartao.Principal);

        vigente.Papel.Should().Be(PapelCartao.Principal);
    }

    [Theory, DomainAutoData]
    public void AlterarPapel_Quando_NaoPrincipal_Deve_ManterOPrincipalVigente(Cartao vigente, SufixoCartao sufixo)
    {
        Cartao cartao = vigente.OutroFinal(sufixo);
        CartoesUsuario sut = vigente.MontarCartoesUsuario(cartao);
        sut.AlterarPapel(vigente, PapelCartao.Principal);

        sut.AlterarPapel(cartao, PapelCartao.Virtual);

        cartao.Papel.Should().Be(PapelCartao.Virtual);
        cartao.OrigemPapel.Should().Be(OrigemPapelCartao.Usuario);
        vigente.Papel.Should().Be(PapelCartao.Principal);
    }

    [Theory, DomainAutoData]
    public void AlterarPapel_Quando_CartaoForaDaColecao_Deve_LancarExcecao(Cartao cartao, SufixoCartao outroSufixo, PapelCartao papel)
    {
        Cartao foraDaColecao = cartao.OutroFinal(outroSufixo);
        CartoesUsuario sut = cartao.MontarCartoesUsuario();

        Action act = () => sut.AlterarPapel(foraDaColecao, papel);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartao");
    }

    [Theory, DomainAutoData]
    public void ObterPrincipal_Quando_BancoComPrincipal_Deve_RetornarOPrincipal(Cartao vigente, SufixoCartao sufixo)
    {
        Cartao adicional = vigente.OutroFinal(sufixo);
        CartoesUsuario sut = adicional.MontarCartoesUsuario(vigente);
        sut.AlterarPapel(vigente, PapelCartao.Principal);

        Maybe<Cartao> result = sut.ObterPrincipal(vigente.Banco);

        result.Should().HaveValue(vigente);
    }

    [Theory, DomainAutoData]
    public void ObterPrincipal_Quando_PrincipalSoEmOutroBanco_Deve_RetornarVazio(Cartao vigente)
    {
        CartoesUsuario sut = vigente.MontarCartoesUsuario();
        sut.AlterarPapel(vigente, PapelCartao.Principal);
        Banco outroBanco = Banco.List.First(banco => banco != vigente.Banco);

        Maybe<Cartao> result = sut.ObterPrincipal(outroBanco);

        result.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void ObterDosFinais_Quando_FinaisComCartao_Deve_DevolverUmCartaoPorFinalNaOrdemDosFinais(Cartao primeiro, SufixoCartao outroSufixo)
    {
        Cartao segundo = primeiro.OutroFinal(outroSufixo);
        CartoesUsuario sut = segundo.MontarCartoesUsuario(primeiro);

        Result<IReadOnlyList<Cartao>, Erro> result = sut.ObterDosFinais(primeiro.Banco, [primeiro.Sufixo, segundo.Sufixo, primeiro.Sufixo]);

        result.Should().Succeed().Which.Should().Equal(primeiro, segundo);
    }

    [Theory, DomainAutoData]
    public void ObterDosFinais_Quando_FinalSemCartao_Deve_RetornarFalha([Frozen] Banco banco, Cartao existente, SufixoCartao outroSufixo)
    {
        Result<IReadOnlyList<Cartao>, Erro> result = existente.MontarCartoesUsuario().ObterDosFinais(banco, [existente.Sufixo, outroSufixo]);

        result.Should().Fail().Which.Should().BeSameAs(ErroCartoesNaoResolvidos.Instancia);
    }

    [Theory, DomainAutoData]
    public void ObterDosFinais_Quando_MesmoFinalEmOutroBanco_Deve_RetornarFalha(Cartao existente)
    {
        Banco outroBanco = Banco.List.First(b => b != existente.Banco);

        Result<IReadOnlyList<Cartao>, Erro> result = existente.MontarCartoesUsuario().ObterDosFinais(outroBanco, [existente.Sufixo]);

        result.Should().Fail().Which.Should().BeSameAs(ErroCartoesNaoResolvidos.Instancia);
    }

    [Theory, DomainAutoData]
    public void ObterDoFinal_Quando_CartaoDoFinalNoMesmoBanco_Deve_RetornarOCartao(
        [Frozen] Banco banco,
        [Frozen] SufixoCartao sufixo,
        Cartao existente)
    {
        Maybe<Cartao> result = existente.MontarCartoesUsuario().ObterDoFinal(banco, sufixo);

        result.Should().HaveValue(existente);
    }

    [Theory, DomainAutoData]
    public void ObterDoFinal_Quando_MesmoFinalEmOutroBanco_Deve_RetornarVazio([Frozen] SufixoCartao sufixo, Cartao existente)
    {
        Banco outroBanco = Banco.List.First(b => b != existente.Banco);

        Maybe<Cartao> result = existente.MontarCartoesUsuario().ObterDoFinal(outroBanco, sufixo);

        result.Should().HaveNoValue();
    }
}
