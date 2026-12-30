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
using System.ComponentModel;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.Agente.Ferramentas;

/// <summary>
/// As ferramentas locais com que o modelo registra o que decidiu para cada transação: a sugestão, conferida pela prévia
/// do vínculo no servidor e entregue ao destino, ou o registro sem sugestão. Nada é gravado, e a sugestão nunca volta ao
/// modelo: ele recebe só se foi aceita e, na recusa, o motivo.
/// </summary>
public sealed class RegistrarSugestaoFerramenta
{
    public const string NomeRegistrarSugestao = "registrar_sugestao";
    public const string NomeRegistrarSemSugestao = "registrar_sem_sugestao";

    private readonly EstadoConciliacao _estado;
    private readonly MesReferencia _mes;
    private readonly AIFunction _preverVinculo;
    private readonly IDestinoSugestoes _destinoSugestoes;

    /// <param name="mes">O mês da conciliação, que a prévia recebe como o da despesa.</param>
    public RegistrarSugestaoFerramenta(
        EstadoConciliacao estado,
        MesReferencia mes,
        AIFunction preverVinculo,
        IDestinoSugestoes destinoSugestoes)
    {
        _estado = estado;
        _mes = mes;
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
        + "sugestão por transação, e cada despesa para uma transação só. Se outra despesa também pode ser a certa, indique "
        + $"até {SugestaoVinculo.QuantidadeMaximaAlternativas} alternativas. Devolve se foi aceita e, se não, o motivo da recusa.";

    private static string DescricaoRegistrarSemSugestao =>
        "Registra uma transação sem vínculo para a qual nenhuma despesa pendente serve, com um motivo curto.";

    public async Task<RegistroSugestaoParaModelo> RegistrarSugestaoAsync(
        [Description($"O id da transação, de {Tools.ListarTransacoesSemVinculo}.")] Guid idTransacao,
        [Description($"O id da despesa, de {Tools.ListarDespesasPendentes}.")] Guid idDespesa,
        [Description("A confiança na sugestão.")] string confianca,
        [Description("Os critérios que pesaram, ao menos um.")] string[] criterios,
        [Description("Por que a despesa é a mais provável, em uma frase.")] string motivo,
        [Description($"Os ids das outras despesas que também podem ser a certa, de {Tools.ListarDespesasPendentes}, da mais provável para a menos.")] Guid[]? alternativas = null,
        CancellationToken cancellationToken = default)
    {
        Result<SugestaoVinculo, MotivoRecusaSugestao> sugestao =
            ConferenciaSugestao.ConferirSugestao(_estado, idTransacao, idDespesa, confianca, criterios, motivo, alternativas);
        if (sugestao.IsFailure)
            return RegistroSugestaoParaModelo.Recusado(sugestao.Error);

        UnitResult<MotivoRecusaSugestao> previa = await ConferirPreviasAsync(sugestao.Value, cancellationToken);
        if (previa.IsFailure)
            return RegistroSugestaoParaModelo.Recusado(previa.Error);

        await _destinoSugestoes.EntregarAsync(sugestao.Value, cancellationToken);
        _estado.RegistrarAceita(sugestao.Value);
        return RegistroSugestaoParaModelo.Aceito();
    }

    public RegistroSugestaoParaModelo RegistrarSemSugestao(
        [Description($"O id da transação, de {Tools.ListarTransacoesSemVinculo}.")] Guid idTransacao,
        [Description("Por que nenhuma despesa pendente serve, em uma frase.")] string motivo)
    {
        return ConferenciaSugestao.ConferirSemSugestao(_estado, idTransacao, motivo)
            .Tap(_estado.RegistrarSemSugestao)
            .Match(_ => RegistroSugestaoParaModelo.Aceito(), RegistroSugestaoParaModelo.Recusado);
    }

    /// <summary>A prévia da despesa sugerida e a de cada alternativa, até a primeira que não passar.</summary>
    private async Task<UnitResult<MotivoRecusaSugestao>> ConferirPreviasAsync(SugestaoVinculo sugestao, CancellationToken cancellationToken)
    {
        UnitResult<MotivoRecusaSugestao> previa =
            await ConferirPreviaAsync(sugestao.IdTransacao, sugestao.IdDespesa, MotivoRecusaSugestao.VinculoIncompativel, cancellationToken);
        foreach (IdDespesa alternativa in sugestao.Alternativas)
        {
            if (previa.IsFailure)
                return previa;

            previa = await ConferirPreviaAsync(sugestao.IdTransacao, alternativa, MotivoRecusaSugestao.AlternativaInvalida, cancellationToken);
        }

        return previa;
    }

    /// <summary>
    /// A prévia do servidor aceita o par quando devolve o vínculo, e o recusa quando devolve o erro. Sem JSON, ou com
    /// exceção, o servidor falhou, e a transação fica anotada como não conferida. O resultado não vai ao modelo.
    /// </summary>
    /// <param name="recusaParIncompativel">O motivo a devolver quando o servidor recusa o par.</param>
    private async Task<UnitResult<MotivoRecusaSugestao>> ConferirPreviaAsync(
        IdTransacao idTransacao,
        IdDespesa idDespesa,
        MotivoRecusaSugestao recusaParIncompativel,
        CancellationToken cancellationToken)
    {
        AIFunctionArguments argumentos = ArgumentosVinculo.Montar(idTransacao, idDespesa, _mes);
        Result<object?> resultado = await ChamadaServidor.ChamarAsync(_preverVinculo, argumentos, cancellationToken);
        JsonObject? vinculo = resultado.IsSuccess ? ResultadoFerramentaServidor.Ler(resultado.Value) : null;
        if (vinculo is null)
        {
            _estado.RegistrarPreviaIndisponivel(idTransacao);
            return MotivoRecusaSugestao.PreviaIndisponivel;
        }

        return UnitResult.SuccessIf(vinculo[ErroParaModelo.Campos.Erro] is null, recusaParIncompativel);
    }

    private static AIFunctionFactoryOptions Opcoes(string nome, string descricao)
    {
        return new AIFunctionFactoryOptions
        {
            Name = nome,
            Description = descricao,
            SerializerOptions = SerializacaoModelo.Opcoes,
        };
    }
}
