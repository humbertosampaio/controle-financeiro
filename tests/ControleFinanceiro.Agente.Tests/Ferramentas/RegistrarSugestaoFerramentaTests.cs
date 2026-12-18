using AutoFixture.Xunit2;
using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Agente.Ferramentas;
using ControleFinanceiro.Agente.Tests.Infraestrutura;
using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using Microsoft.Extensions.AI;
using NSubstitute;

namespace ControleFinanceiro.Agente.Tests.Ferramentas;

public sealed class RegistrarSugestaoFerramentaTests
{
    private const string Motivo = "O beneficiário e o valor batem.";

    private readonly IDestinoSugestoes _destinoSugestoes = Substitute.For<IDestinoSugestoes>();
    private readonly EstadoConciliacao _estado = new();

    [Theory, DomainAutoData]
    public async Task RegistrarSugestaoAsync_Quando_ParListadoEAceitoPelaPrevia_Deve_EntregarASugestao(
        Guid idTransacao,
        Guid idDespesa,
        NivelConfianca confianca,
        CriterioSugestao criterio)
    {
        RegistrarSugestaoFerramenta sut = Montar(idTransacao, idDespesa);

        RegistroSugestaoParaModelo resultado =
            await sut.RegistrarSugestaoAsync(idTransacao, idDespesa, confianca.Name, [criterio.Name], Motivo, CancellationToken.None);

        resultado.Should().Be(RegistroSugestaoParaModelo.Aceito());
        await _destinoSugestoes.Received(1).EntregarAsync(
            Arg.Is<SugestaoVinculo>(sugestao => sugestao.IdTransacao == IdTransacao.From(idTransacao)
                && sugestao.IdDespesa == IdDespesa.From(idDespesa)
                && sugestao.Confianca == confianca
                && sugestao.Criterios.SetEquals(new[] { criterio })
                && sugestao.Motivo.Value == Motivo),
            Arg.Any<CancellationToken>());
    }

    [Theory, AutoData]
    public async Task RegistrarSugestaoAsync_Quando_PreviaDevolveErro_Deve_RecusarComVinculoIncompativel(Guid idTransacao, Guid idDespesa)
    {
        RegistrarSugestaoFerramenta sut = Montar(idTransacao, idDespesa, ServidorDeTeste.PreverVinculoComErro());

        RegistroSugestaoParaModelo resultado = await RegistrarAsync(sut, idTransacao, idDespesa);

        resultado.Should().Be(RegistroSugestaoParaModelo.Recusado(MotivoRecusaSugestao.VinculoIncompativel));
        await _destinoSugestoes.DidNotReceiveWithAnyArgs().EntregarAsync(default!, default);
    }

    /// <summary>A ferramenta com a transação e a despesa já listadas na conversa.</summary>
    private RegistrarSugestaoFerramenta Montar(Guid idTransacao, Guid idDespesa, AIFunction? preverVinculo = null)
    {
        _estado.AnotarListagem(Tools.ListarTransacoesSemVinculo, ServidorDeTeste.TransacoesListadas(idTransacao));
        _estado.AnotarListagem(Tools.ListarDespesasPendentes, ServidorDeTeste.DespesasListadas(idDespesa));

        return new RegistrarSugestaoFerramenta(_estado, preverVinculo ?? ServidorDeTeste.PreverVinculoAceito(), _destinoSugestoes);
    }

    /// <summary>Uma sugestão válida para o par, para os casos em que só os ids decidem.</summary>
    private static Task<RegistroSugestaoParaModelo> RegistrarAsync(RegistrarSugestaoFerramenta sut, Guid idTransacao, Guid idDespesa)
    {
        return sut.RegistrarSugestaoAsync(
            idTransacao,
            idDespesa,
            NivelConfianca.Alta.Name,
            [CriterioSugestao.Valor.Name],
            Motivo,
            CancellationToken.None);
    }
}
