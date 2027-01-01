using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Importacoes.Sincronizar;

/// <summary>
/// Sincroniza com o Open Finance o extrato de cada conta e as faturas fechadas de cada cartão das conexões configuradas,
/// pelo <see cref="SincronizacaoOpenFinanceAppService"/>, cada conta e cada fatura no seu commit, no período escolhido ou
/// no padrão de cada origem. A conta, o cartão ou a fatura recusados vão no corpo do 200, com o código e a mensagem, e os
/// outros são gravados. Quando a sincronização inteira falha, nada é gravado: 422 se o período escolhido termina depois
/// de hoje; e, na listagem das conexões, 503 se a fonte está fora do ar, 502 se ela recusou o pedido ou
/// respondeu algo que a leitura não entende.
/// </summary>
public sealed class SincronizarEndpoint : Endpoint<SincronizarRequest, SincronizarResponse>
{
    private readonly IUsuarioAtual _usuarioAtual;
    private readonly SincronizacaoOpenFinanceAppService _sincronizacaoOpenFinanceAppService;

    public SincronizarEndpoint(IUsuarioAtual usuarioAtual, SincronizacaoOpenFinanceAppService sincronizacaoOpenFinanceAppService)
    {
        _usuarioAtual = usuarioAtual;
        _sincronizacaoOpenFinanceAppService = sincronizacaoOpenFinanceAppService;
    }

    public override void Configure()
    {
        Post("sincronizacoes");
        Description(rota => rota
            .ProducesProblemDetails(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblemDetails(StatusCodes.Status502BadGateway)
            .ProducesProblemDetails(StatusCodes.Status503ServiceUnavailable));
    }

    public override async Task HandleAsync(SincronizarRequest req, CancellationToken ct)
    {
        await _sincronizacaoOpenFinanceAppService
            .SincronizarAsync(_usuarioAtual.Id, LerPeriodoEscolhido(req), ct)
            .Match(
                sincronizada => Send.OkAsync(SincronizarResponse.Ler(sincronizada), ct),
                falha => EnviarFalhaAsync(falha, ct));
    }

    /// <summary>O período do pedido, que o validator já conferiu: os dois campos ou nenhum, o início até o fim.</summary>
    private static Maybe<Periodo> LerPeriodoEscolhido(SincronizarRequest req)
    {
        if (req.Inicio is not DateOnly inicio || req.Fim is not DateOnly fim)
            return Maybe<Periodo>.None;

        return Periodo.Criar(inicio, fim).Value;
    }

    private async Task EnviarFalhaAsync(FalhaSincronizacao falha, CancellationToken ct)
    {
        switch (falha)
        {
            case FalhaSincronizacao.PeriodoRecusado recusado:
                AddError(r => r.Fim, recusado.Erro.Descricao);
                await Send.ErrorsAsync(StatusCodes.Status422UnprocessableEntity, ct);
                break;

            case FalhaSincronizacao.ListagemConexoesFalhou(FalhaOpenFinance falhaListagem):
                await EnviarFalhaListagemAsync(falhaListagem, ct);
                break;

            default:
                throw new InvalidOperationException($"Falha da sincronização sem status mapeado: {falha}");
        }
    }

    private async Task EnviarFalhaListagemAsync(FalhaOpenFinance falha, CancellationToken ct)
    {
        int status = falha.Tipo switch
        {
            TipoFalhaOpenFinance tipo when tipo == TipoFalhaOpenFinance.Indisponivel => StatusCodes.Status503ServiceUnavailable,
            TipoFalhaOpenFinance tipo when tipo == TipoFalhaOpenFinance.Autenticacao
                || tipo == TipoFalhaOpenFinance.ConexaoExpirada
                || tipo == TipoFalhaOpenFinance.RespostaInvalida => StatusCodes.Status502BadGateway,
            _ => throw new InvalidOperationException($"Falha do Open Finance sem status mapeado: {falha.Tipo}"),
        };

        AddError(falha.Mensagem);
        await Send.ErrorsAsync(status, ct);
    }
}
