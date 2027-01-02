using AutoFixture;
using ControleFinanceiro.Agente.Avaliacao;
using ControleFinanceiro.Agente.Cli;
using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Agente.Vinculacao;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Sugestoes;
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
        CriteriosSugestao criterios = CriteriosSugestao.Criar([CriterioSugestao.Data, CriterioSugestao.Beneficiario]).Value;
        SugestaoVinculo sugestao = SugestaoVinculo.Criar(idTransacao, idDespesa, confianca, criterios, motivo, alternativas: []).Value;

        string linha = SaidaConsole.Linha(sugestao);

        JsonNode esperado = JsonNode.Parse($$"""
            {
              "tipo": "sugestao",
              "idTransacao": "{{idTransacao}}",
              "idDespesa": "{{idDespesa}}",
              "confianca": "{{confianca.Name}}",
              "criterios": ["Beneficiario", "Data"],
              "motivo": "{{motivo}}",
              "alternativas": []
            }
            """)!;
        JsonNode.DeepEquals(JsonNode.Parse(linha), esperado).Should().BeTrue(linha);
    }

    [Theory, DomainAutoData]
    public void Linha_Quando_SugestaoComAlternativas_Deve_EscreverOsIdsNaOrdem(SugestaoVinculo sugestao, IdDespesa primeiraAlternativa, IdDespesa segundaAlternativa)
    {
        string linha = SaidaConsole.Linha(sugestao.ComAlternativas(primeiraAlternativa, segundaAlternativa));

        JsonNode esperado = JsonNode.Parse($$"""["{{primeiraAlternativa}}", "{{segundaAlternativa}}"]""")!;
        JsonNode.DeepEquals(JsonNode.Parse(linha)!["alternativas"], esperado).Should().BeTrue(linha);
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
    public void Linha_Quando_VinculoAutomaticoGravado_Deve_EscreverOsIdsEAConfianca(VinculoAutomaticoGravado vinculo)
    {
        string linha = SaidaConsole.Linha(vinculo);

        JsonNode esperado = JsonNode.Parse($$"""
            {
              "tipo": "vinculo",
              "origem": "automatico",
              "idTransacao": "{{vinculo.IdTransacao}}",
              "idDespesa": "{{vinculo.IdDespesa}}",
              "confianca": "{{vinculo.Confianca.Name}}"
            }
            """)!;
        JsonNode.DeepEquals(JsonNode.Parse(linha), esperado).Should().BeTrue(linha);
    }

    /// <summary>As mesmas chaves do automático, com a confiança nula: quem lê a saída não trata a chave ausente.</summary>
    [Theory, DomainAutoData]
    public void Linha_Quando_VinculoEscolhidoGravado_Deve_EscreverOsIdsSemAConfianca(VinculoEscolhidoGravado vinculo)
    {
        string linha = SaidaConsole.Linha(vinculo);

        JsonNode esperado = JsonNode.Parse($$"""
            {
              "tipo": "vinculo",
              "origem": "escolhido",
              "idTransacao": "{{vinculo.IdTransacao}}",
              "idDespesa": "{{vinculo.IdDespesa}}",
              "confianca": null
            }
            """)!;
        JsonNode.DeepEquals(JsonNode.Parse(linha), esperado).Should().BeTrue(linha);
    }

    /// <summary>Das pendentes, a que o servidor recusou traz o motivo, e a que ficou abaixo do limiar, nulo.</summary>
    [Theory, DomainAutoData]
    public void Linha_Quando_Relato_Deve_EscreverOsCamposDoRelato(
        SugestaoVinculo[] aceitas,
        VinculoAutomaticoGravado vinculoAutomatico,
        VinculoEscolhidoGravado[] vinculosEscolhidos,
        SugestaoVinculo sugestaoRecusada,
        SugestaoVinculo sugestaoAbaixoLimiar,
        TransacaoSemSugestao semSugestao,
        IdTransacao naoAvaliada,
        UsoTokens uso)
    {
        ResultadoConciliacao resultado = new(
            new RelatoConciliacao(aceitas, [semSugestao], [naoAvaliada], uso),
            new VinculacaoSugestoes(
                [vinculoAutomatico],
                vinculosEscolhidos,
                [new SugestaoPendente(sugestaoRecusada, "O vínculo é ambíguo."), new SugestaoPendente(sugestaoAbaixoLimiar, Falha: null)]));

        string linha = SaidaConsole.Linha(resultado);

        JsonNode esperado = JsonNode.Parse($$"""
            {
              "tipo": "relato",
              "aceitas": {{aceitas.Length}},
              "vinculadas": {{1 + vinculosEscolhidos.Length}},
              "pendentes": [
                { "idTransacao": "{{sugestaoRecusada.IdTransacao}}", "idDespesa": "{{sugestaoRecusada.IdDespesa}}", "falha": "O vínculo é ambíguo." },
                { "idTransacao": "{{sugestaoAbaixoLimiar.IdTransacao}}", "idDespesa": "{{sugestaoAbaixoLimiar.IdDespesa}}", "falha": null }
              ],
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
        RelatoConciliacao relato = new(Aceitas: [], SemSugestao: [], NaoAvaliadas: [], new UsoTokens(Entrada: 0, Saida: 0));

        string linha = SaidaConsole.Linha(new ResultadoConciliacao(relato, VinculacaoSugestoes.DeixarPendentes(relato.Aceitas)));

        JsonNode esperado = JsonNode.Parse("""
            {
              "tipo": "relato",
              "aceitas": 0,
              "vinculadas": 0,
              "pendentes": [],
              "semSugestao": [],
              "naoAvaliadas": [],
              "tokensEntrada": 0,
              "tokensSaida": 0
            }
            """)!;
        JsonNode.DeepEquals(JsonNode.Parse(linha), esperado).Should().BeTrue(linha);
    }

    [Theory, DomainAutoData]
    public void Linha_Quando_TransacaoAvaliada_Deve_EscreverOsIdsOResultadoEAConfianca(
        IdTransacao idTransacao,
        IdDespesa despesaEsperada,
        IdDespesa despesaSugerida,
        NivelConfianca confianca)
    {
        TransacaoAvaliada transacao = new(
            idTransacao,
            GrupoAvaliacao.ComVinculoNoMes,
            despesaEsperada,
            despesaSugerida,
            confianca,
            [NivelConfianca.Media, NivelConfianca.Alta],
            ResultadoAvaliacao.Erro,
            ApenasDocumento: true);

        string linha = SaidaConsole.Linha(transacao);

        JsonNode esperado = JsonNode.Parse($$"""
            {
              "tipo": "transacaoAvaliada",
              "idTransacao": "{{idTransacao}}",
              "idDespesaEsperada": "{{despesaEsperada}}",
              "idDespesaSugerida": "{{despesaSugerida}}",
              "confianca": "{{confianca.Name}}",
              "limiaresVinculoAutomatico": ["Média", "Alta"],
              "grupo": "ComVinculoNoMes",
              "resultado": "Erro",
              "apenasDocumento": true
            }
            """)!;
        JsonNode.DeepEquals(JsonNode.Parse(linha), esperado).Should().BeTrue(linha);
    }

    /// <summary>Sem par no gabarito e sem sugestão, as chaves ficam, com nulo: quem lê a saída não trata a chave ausente.</summary>
    [Theory, DomainAutoData]
    public void Linha_Quando_TransacaoSemParESemSugestao_Deve_EscreverNulos(IdTransacao idTransacao)
    {
        TransacaoAvaliada transacao = new(
            idTransacao,
            GrupoAvaliacao.SemVinculo,
            IdDespesaEsperada: null,
            IdDespesaSugerida: null,
            Confianca: null,
            LimiaresVinculoAutomatico: [],
            ResultadoAvaliacao.NaoAvaliada,
            ApenasDocumento: false);

        string linha = SaidaConsole.Linha(transacao);

        JsonNode esperado = JsonNode.Parse($$"""
            {
              "tipo": "transacaoAvaliada",
              "idTransacao": "{{idTransacao}}",
              "idDespesaEsperada": null,
              "idDespesaSugerida": null,
              "confianca": null,
              "limiaresVinculoAutomatico": [],
              "grupo": "SemVinculo",
              "resultado": "NaoAvaliada",
              "apenasDocumento": false
            }
            """)!;
        JsonNode.DeepEquals(JsonNode.Parse(linha), esperado).Should().BeTrue(linha);
    }

    [Fact]
    public void Linha_Quando_RelatorioAvaliacao_Deve_EscreverOsAgregados()
    {
        ContagemAvaliacao umAcertoUmErro = new(Acerto: 1, Erro: 1, SemSugestao: 0, NaoAvaliada: 0, SugestaoIndevida: 0);
        ContagemAvaliacao vazia = new(Acerto: 0, Erro: 0, SemSugestao: 0, NaoAvaliada: 0, SugestaoIndevida: 0);
        ContagemAvaliacao umaSemSugestao = new(Acerto: 0, Erro: 0, SemSugestao: 1, NaoAvaliada: 0, SugestaoIndevida: 0);
        RelatorioAvaliacao relatorio = new(
            umAcertoUmErro,
            umaSemSugestao,
            vazia,
            new Dictionary<NivelConfianca, ContagemAvaliacao>
            {
                [NivelConfianca.Baixa] = vazia,
                [NivelConfianca.Media] = vazia,
                [NivelConfianca.Alta] = umAcertoUmErro,
            },
            new Dictionary<NivelConfianca, ContagemAvaliacao>
            {
                [NivelConfianca.Media] = umAcertoUmErro,
                [NivelConfianca.Alta] = vazia,
            },
            vazia,
            QuantidadeDespesasComTransacaoForaDoMes: 2,
            Transacoes: [],
            new UsoTokens(Entrada: 14000, Saida: 900));

        string linha = SaidaConsole.Linha(relatorio, [(MesReferencia)(3, 2026)], modelo: "claude-teste");

        const string Vazia = """{ "acerto": 0, "erro": 0, "semSugestao": 0, "naoAvaliada": 0, "sugestaoIndevida": 0, "total": 0 }""";
        const string UmAcertoUmErro = """{ "acerto": 1, "erro": 1, "semSugestao": 0, "naoAvaliada": 0, "sugestaoIndevida": 0, "total": 2 }""";
        JsonNode esperado = JsonNode.Parse($$"""
            {
              "tipo": "avaliacao",
              "meses": ["03/2026"],
              "modelo": "claude-teste",
              "taxaAcerto": 0.5,
              "comVinculoNoMes": {{UmAcertoUmErro}},
              "semVinculo": { "acerto": 0, "erro": 0, "semSugestao": 1, "naoAvaliada": 0, "sugestaoIndevida": 0, "total": 1 },
              "foraDoMes": {{Vazia}},
              "porConfianca": { "Baixa": {{Vazia}}, "Média": {{Vazia}}, "Alta": {{UmAcertoUmErro}} },
              "porLimiarVinculoAutomatico": {
                "Média": { "acerto": 1, "erro": 1, "semSugestao": 0, "naoAvaliada": 0, "sugestaoIndevida": 0, "total": 2, "taxaSugestoesErradas": 0.5 },
                "Alta": { "acerto": 0, "erro": 0, "semSugestao": 0, "naoAvaliada": 0, "sugestaoIndevida": 0, "total": 0, "taxaSugestoesErradas": null }
              },
              "apenasDocumento": {{Vazia}},
              "taxaAcertoApenasDocumento": null,
              "despesasComTransacaoForaDoMes": 2,
              "tokensEntrada": 14000,
              "tokensSaida": 900
            }
            """)!;
        JsonNode.DeepEquals(JsonNode.Parse(linha), esperado).Should().BeTrue(linha);
    }

    [Theory, DomainAutoData]
    public void Linha_Quando_RelatorioDeMaisDeUmMes_Deve_EscreverOPeriodoComOsMesesEmOrdem(RelatorioAvaliacao relatorio, string modelo)
    {
        JsonNode linha = JsonNode.Parse(SaidaConsole.Linha(relatorio, [(MesReferencia)(12, 2025), (MesReferencia)(1, 2026)], modelo))!;

        ((string?)linha["tipo"]).Should().Be("avaliacaoPeriodo");
        JsonNode.DeepEquals(linha["meses"], JsonNode.Parse("""["12/2025", "01/2026"]""")).Should().BeTrue(linha.ToJsonString());
    }
}
