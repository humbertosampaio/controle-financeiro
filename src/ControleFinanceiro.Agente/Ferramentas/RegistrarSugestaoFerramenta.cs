using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.AI;
using ModelContextProtocol;
using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Agente.Ferramentas;

/// <summary>
/// As ferramentas locais com que o modelo registra o que decidiu para cada transação: a sugestão, conferida pela prévia
/// do vínculo no servidor e entregue ao destino, ou o registro sem sugestão. Nada é gravado, e a sugestão nunca volta ao
/// modelo: ele recebe só se foi aceita e, na recusa, o motivo.
/// </summary>
public sealed class RegistrarSugestaoFerramenta
{
    /// <summary>
    /// As opções do SDK do MCP sem as propriedades nulas: desde a 2.4.1, as do SDK escrevem os nulos, e o registro de uma
    /// sugestão aceita levaria a recusa vazia junto.
    /// </summary>
    private static readonly JsonSerializerOptions _opcoesRegistro = new(McpJsonUtilities.DefaultOptions)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public const string NomeRegistrarSugestao = "registrar_sugestao";
    public const string NomeRegistrarSemSugestao = "registrar_sem_sugestao";

    private readonly EstadoConciliacao _estado;
    private readonly AIFunction _preverVinculo;
    private readonly IDestinoSugestoes _destinoSugestoes;

    public RegistrarSugestaoFerramenta(EstadoConciliacao estado, AIFunction preverVinculo, IDestinoSugestoes destinoSugestoes)
    {
        _estado = estado;
        _preverVinculo = preverVinculo;
        _destinoSugestoes = destinoSugestoes;
        Funcoes =
        [
            AIFunctionFactory.Create(RegistrarSugestaoAsync, Opcoes(NomeRegistrarSugestao, DescricaoRegistrarSugestao)),
            AIFunctionFactory.Create(RegistrarSemSugestao, Opcoes(NomeRegistrarSemSugestao, DescricaoRegistrarSemSugestao)),
        ];
    }

    /// <summary>As duas ferramentas, como o modelo as recebe.</summary>
    public IReadOnlyList<AIFunction> Funcoes { get; }

    private static string DescricaoRegistrarSugestao =>
        "Registra a despesa pendente mais provável para uma transação sem vínculo, com a confiança "
        + $"({string.Join(", ", NivelConfianca.List.OrderBy(nivel => nivel.Value))}), os critérios que pesaram "
        + $"({string.Join(", ", CriterioSugestao.List.OrderBy(criterio => criterio.Value))}) e um motivo curto. Uma "
        + "sugestão por transação, e cada despesa para uma transação só. Devolve se foi aceita e, se não, o motivo da recusa.";

    private static string DescricaoRegistrarSemSugestao =>
        "Registra uma transação sem vínculo para a qual nenhuma despesa pendente serve, com um motivo curto.";

    public async Task<RegistroSugestaoParaModelo> RegistrarSugestaoAsync(
        [Description($"O id da transação, de {Tools.ListarTransacoesSemVinculo}.")] Guid idTransacao,
        [Description($"O id da despesa, de {Tools.ListarDespesasPendentes}.")] Guid idDespesa,
        [Description("A confiança na sugestão.")] string confianca,
        [Description("Os critérios que pesaram, ao menos um.")] string[] criterios,
        [Description("Por que a despesa é a mais provável, em uma frase.")] string motivo,
        CancellationToken cancellationToken)
    {
        IdTransacao transacao = IdTransacao.From(idTransacao);
        IdDespesa despesa = IdDespesa.From(idDespesa);

        if (!_estado.TransacaoListada(transacao))
            return RegistroSugestaoParaModelo.Recusado(MotivoRecusaSugestao.TransacaoDesconhecida);
        if (_estado.TransacaoAvaliada(transacao))
            return RegistroSugestaoParaModelo.Recusado(MotivoRecusaSugestao.TransacaoJaAvaliada);
        if (!_estado.DespesaListada(despesa))
            return RegistroSugestaoParaModelo.Recusado(MotivoRecusaSugestao.DespesaDesconhecida);
        if (_estado.DespesaSugerida(despesa))
            return RegistroSugestaoParaModelo.Recusado(MotivoRecusaSugestao.DespesaJaSugerida);
        if (!NivelConfianca.TryFromName(confianca, ignoreCase: true, out NivelConfianca nivel))
            return RegistroSugestaoParaModelo.Recusado(MotivoRecusaSugestao.ConfiancaInvalida);
        if (!LerCriterios(criterios, out CriterioSugestao[] criteriosLidos))
            return RegistroSugestaoParaModelo.Recusado(MotivoRecusaSugestao.CriterioInvalido);

        Result<TextoObrigatorio> motivoLido = TextoObrigatorio.Criar(motivo);
        if (motivoLido.IsFailure)
            return RegistroSugestaoParaModelo.Recusado(MotivoRecusaSugestao.MotivoVazio);

        // Os critérios e o motivo já foram conferidos acima: uma falha aqui é de uma regra nova da sugestão.
        Result<SugestaoVinculo> sugestao = SugestaoVinculo.Criar(transacao, despesa, nivel, criteriosLidos, motivoLido.Value);
        if (sugestao.IsFailure)
            return RegistroSugestaoParaModelo.Recusado(MotivoRecusaSugestao.SugestaoInvalida);
        if (!await VinculoAceitoAsync(idTransacao, idDespesa, cancellationToken))
            return RegistroSugestaoParaModelo.Recusado(MotivoRecusaSugestao.VinculoIncompativel);

        await _destinoSugestoes.EntregarAsync(sugestao.Value, cancellationToken);
        _estado.RegistrarAceita(sugestao.Value);
        return RegistroSugestaoParaModelo.Aceito();
    }

    public RegistroSugestaoParaModelo RegistrarSemSugestao(
        [Description($"O id da transação, de {Tools.ListarTransacoesSemVinculo}.")] Guid idTransacao,
        [Description("Por que nenhuma despesa pendente serve, em uma frase.")] string motivo)
    {
        IdTransacao transacao = IdTransacao.From(idTransacao);

        if (!_estado.TransacaoListada(transacao))
            return RegistroSugestaoParaModelo.Recusado(MotivoRecusaSugestao.TransacaoDesconhecida);
        if (_estado.TransacaoAvaliada(transacao))
            return RegistroSugestaoParaModelo.Recusado(MotivoRecusaSugestao.TransacaoJaAvaliada);

        Result<TextoObrigatorio> motivoLido = TextoObrigatorio.Criar(motivo);
        if (motivoLido.IsFailure)
            return RegistroSugestaoParaModelo.Recusado(MotivoRecusaSugestao.MotivoVazio);

        _estado.RegistrarSemSugestao(transacao, motivoLido.Value);
        return RegistroSugestaoParaModelo.Aceito();
    }

    /// <summary>Os critérios pelo nome, sem diferenciar maiúsculas; falha sem critério ou com um nome fora da lista.</summary>
    private static bool LerCriterios(string[]? nomes, out CriterioSugestao[] criterios)
    {
        criterios = [];
        if (nomes is null || nomes.Length == 0)
            return false;

        List<CriterioSugestao> lidos = [];
        foreach (string nome in nomes)
        {
            if (!CriterioSugestao.TryFromName(nome, ignoreCase: true, out CriterioSugestao criterio))
                return false;

            lidos.Add(criterio);
        }

        criterios = lidos.ToArray();
        return true;
    }

    /// <summary>A prévia do servidor aceita o par quando devolve o vínculo, e não o erro. O resultado não vai ao modelo.</summary>
    private async Task<bool> VinculoAceitoAsync(Guid idTransacao, Guid idDespesa, CancellationToken cancellationToken)
    {
        AIFunctionArguments argumentos = new() { [Tools.Parametros.IdTransacao] = idTransacao, [Tools.Parametros.IdDespesa] = idDespesa };
        object? resultado = await _preverVinculo.InvokeAsync(argumentos, cancellationToken);
        JsonObject? vinculo = ResultadoFerramentaServidor.Ler(resultado);

        return vinculo is not null && vinculo[VinculoParaModelo.Campos.Erro] is null;
    }

    private static AIFunctionFactoryOptions Opcoes(string nome, string descricao)
    {
        return new AIFunctionFactoryOptions
        {
            Name = nome,
            Description = descricao,
            SerializerOptions = _opcoesRegistro,
        };
    }
}
