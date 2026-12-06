using AutoFixture;
using ControleFinanceiro.Agente.Cli;
using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.Agente.Tests.Cli;

/// <summary>
/// As linhas JSON da saída são contrato de quem as lê (a medição da taxa de acerto): as chaves e os valores de tipo vão
/// literais no assert, e não pelas constantes do <see cref="SaidaConsole"/>.
/// </summary>
public sealed class SaidaConsoleTests
{
    [Theory, DomainAutoData]
    public void Linha_Quando_Sugestao_Deve_EscreverOsCamposComOsCriteriosPelaOrdemDoCodigo(
        IdTransacao idTransacao,
        IdDespesa idDespesa,
        NivelConfianca confianca,
        TextoObrigatorio motivo)
    {
        SugestaoVinculo sugestao = SugestaoVinculo
            .Criar(idTransacao, idDespesa, confianca, [CriterioSugestao.Data, CriterioSugestao.Beneficiario], motivo)
            .Value;

        string linha = SaidaConsole.Linha(sugestao);

        JsonNode esperado = JsonNode.Parse($$"""
            {
              "tipo": "sugestao",
              "idTransacao": "{{idTransacao}}",
              "idDespesa": "{{idDespesa}}",
              "confianca": "{{confianca.Name}}",
              "criterios": ["Beneficiario", "Data"],
              "motivo": "{{motivo}}"
            }
            """)!;
        JsonNode.DeepEquals(JsonNode.Parse(linha), esperado).Should().BeTrue(linha);
    }

    /// <summary>A saída é lida por gente e por script: o acento sai como está, e não como <c>á</c>.</summary>
    [Theory, DomainAutoData]
    public void Linha_Quando_MotivoComAcento_Deve_EscreverOAcentoSemEscapar(Fixture fixture)
    {
        TextoObrigatorio motivo = (TextoObrigatorio)"O beneficiário e o valor batem.";
        fixture.Inject(motivo);
        SugestaoVinculo sugestao = fixture.Create<SugestaoVinculo>();

        string linha = SaidaConsole.Linha(sugestao);

        linha.Should().Contain("\"motivo\":\"O beneficiário e o valor batem.\"");
    }

    [Theory, DomainAutoData]
    public void Linha_Quando_Relato_Deve_EscreverOsCamposDoRelato(
        int quantidadeAceitas,
        TransacaoSemSugestao semSugestao,
        IdTransacao naoAvaliada,
        UsoTokens uso)
    {
        RelatoConciliacao relato = new(quantidadeAceitas, [semSugestao], [naoAvaliada], uso);

        string linha = SaidaConsole.Linha(relato);

        JsonNode esperado = JsonNode.Parse($$"""
            {
              "tipo": "relato",
              "aceitas": {{quantidadeAceitas}},
              "semSugestao": [{ "idTransacao": "{{semSugestao.IdTransacao}}", "motivo": "{{semSugestao.Motivo}}" }],
              "naoAvaliadas": ["{{naoAvaliada}}"],
              "tokensEntrada": {{uso.Entrada}},
              "tokensSaida": {{uso.Saida}}
            }
            """)!;
        JsonNode.DeepEquals(JsonNode.Parse(linha), esperado).Should().BeTrue(linha);
    }

    /// <summary>A conciliação sem nada a relatar mantém as listas, vazias: quem lê a saída não precisa tratar a chave ausente.</summary>
    [Fact]
    public void Linha_Quando_RelatoSemTransacoes_Deve_EscreverAsListasVazias()
    {
        RelatoConciliacao relato = new(QuantidadeAceitas: 0, SemSugestao: [], NaoAvaliadas: [], new UsoTokens(Entrada: 0, Saida: 0));

        string linha = SaidaConsole.Linha(relato);

        JsonNode esperado = JsonNode.Parse("""
            {
              "tipo": "relato",
              "aceitas": 0,
              "semSugestao": [],
              "naoAvaliadas": [],
              "tokensEntrada": 0,
              "tokensSaida": 0
            }
            """)!;
        JsonNode.DeepEquals(JsonNode.Parse(linha), esperado).Should().BeTrue(linha);
    }
}
