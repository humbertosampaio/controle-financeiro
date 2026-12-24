using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations;
using ControleFinanceiro.Tests.Shared.Respostas;
using CSharpFunctionalExtensions;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

public sealed class SincronizacaoParaModeloTests
{
    [Theory, SincronizacaoAutoData]
    public void Serializar_Quando_ConexaoAtualizada_Deve_TerApenasOBancoAsContasEOsCartoes(
        ConexaoSincronizadaDto conexao,
        ContaOpenFinance conta,
        CartaoOpenFinance cartao,
        RecusaOrigemDto recusa)
    {
        ConexaoSincronizadaDto comOrigens = conexao with { Contas = [new ContaSincronizadaDto(conta, recusa)], Cartoes = [new CartaoSincronizadoDto(cartao, recusa)] };

        JsonObject json = ConexaoSincronizadaParaModelo.De(comOrigens).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("banco", "contas", "cartoes");
        json.Texto("banco").Should().Be(conexao.Conexao.Banco.Name);
        json["contas"]!.AsArray().Should().HaveSameCount(comOrigens.Contas);
        json["cartoes"]!.AsArray().Should().HaveSameCount(comOrigens.Cartoes);
    }

    [Theory, SincronizacaoAutoData]
    public void Serializar_Quando_AutorizacaoExpirada_Deve_LevarAFalhaComAsListasVazias(ConexaoSincronizadaDto conexao, string falhaAutorizacao)
    {
        ConexaoSincronizadaDto expirada = conexao with { Autorizacao = Result.Failure(falhaAutorizacao) };

        JsonObject json = ConexaoSincronizadaParaModelo.De(expirada).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("banco", "falha", "contas", "cartoes");
        json.Texto("falha").Should().Be(falhaAutorizacao);
        json["contas"]!.AsArray().Should().BeEmpty();
        json["cartoes"]!.AsArray().Should().BeEmpty();
    }

    [Theory, SincronizacaoAutoData]
    public void Serializar_Quando_ConsentimentoEAtualizacaoFalham_Deve_LevarOsAvisosNaOrdem(
        ConexaoSincronizadaDto conexao,
        string avisoConsentimento,
        string avisoAtualizacao)
    {
        ConexaoSincronizadaDto comAvisos = conexao with
        {
            Consentimento = Result.Failure(avisoConsentimento),
            Atualizacao = Result.Failure(avisoAtualizacao),
        };

        JsonObject json = ConexaoSincronizadaParaModelo.De(comAvisos).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("banco", "avisos", "contas", "cartoes");
        json["avisos"]!.AsArray().Select(aviso => aviso!.GetValue<string>()).Should().Equal(avisoConsentimento, avisoAtualizacao);
    }

    [Theory, SincronizacaoAutoData]
    public void Serializar_Quando_SincronizacaoAconteceu_Deve_TerApenasAsConexoes(ConexaoSincronizadaDto conexao, ConexaoSincronizadaDto outraConexao)
    {
        SincronizacaoDto sincronizacao = new([conexao, outraConexao]);

        JsonObject json = SincronizacaoParaModelo.De(sincronizacao).Serializar();

        json.Select(campo => campo.Key).Should().Equal("conexoes");
        json["conexoes"]!.AsArray().Select(item => item!.AsObject().Texto("banco"))
            .Should().Equal(conexao.Conexao.Banco.Name, outraConexao.Conexao.Banco.Name);
    }

    [Fact]
    public void Serializar_Quando_Falha_Deve_TerApenasOErro()
    {
        JsonObject json = SincronizacaoParaModelo.Falha(ErrosParaModelo.Sincronizacao.Indisponivel).Serializar();

        json.Select(campo => campo.Key).Should().Equal("erro");
    }

    /// <summary>
    /// A conexão pedida pelo teste está atualizada, com as conferências passando e sem contas nem cartões: o caso que muda
    /// uma delas, ou acrescenta origens, parte dela com <c>with</c>. As origens da <see cref="ConexaoOpenFinance"/> ficam
    /// vazias, porque a saída lê as contas e os cartões do relato.
    /// </summary>
    private sealed class SincronizacaoAutoDataAttribute : DomainAutoDataAttribute
    {
        public SincronizacaoAutoDataAttribute()
            : base(fixture =>
            {
                fixture.Customize(new TextoSemDocumentoCustomization());
                fixture.Register((Banco banco) => ConexaoOpenFinance.Criar(banco, SituacaoConexaoOpenFinance.Atualizada, consentimentoVenceEm: null, origens: []));
                fixture.Register((ConexaoOpenFinance conexaoOpenFinance) =>
                    new ConexaoSincronizadaDto(conexaoOpenFinance, Result.Success(), Result.Success(), Result.Success(), Contas: [], Cartoes: []));
            })
        {
        }
    }
}
