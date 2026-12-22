using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Importacoes.Sincronizar;

/// <summary>
/// Sincroniza com o Open Finance o extrato de cada conta e as faturas fechadas de cada cartão das conexões configuradas,
/// pelo <see cref="SincronizacaoOpenFinanceAppService"/>, cada conta e cada fatura no seu commit, no período escolhido ou
/// no padrão de cada origem. A conta, o cartão ou a fatura recusados vão no corpo do 200, com o código e a mensagem, e os
/// outros são gravados. Quando a sincronização inteira falha, nada é gravado: 422 se o período escolhido não cabe no
/// histórico do Open Finance; e, na listagem das conexões, 503 se a fonte está fora do ar, 502 se ela recusou o pedido ou
/// respondeu algo que a leitura não entende.
/// </summary>
public sealed class SincronizarEndpoint : Endpoint<SincronizarRequest, SincronizarResponse>
{
    private readonly SincronizacaoOpenFinanceAppService _sincronizacaoOpenFinanceAppService;

    public SincronizarEndpoint(SincronizacaoOpenFinanceAppService sincronizacaoOpenFinanceAppService)
    {
        _sincronizacaoOpenFinanceAppService = sincronizacaoOpenFinanceAppService;
    }

    public override void Configure()
    {
        Post("usuarios/{idUsuario}/sincronizacoes");
        AllowAnonymous();
    }

    public override async Task HandleAsync(SincronizarRequest req, CancellationToken ct)
    {
        Result<SincronizacaoDto, FalhaSincronizacao> sincronizacao =
            await _sincronizacaoOpenFinanceAppService.SincronizarAsync(IdUsuario.From(req.IdUsuario), LerPeriodoEscolhido(req), ct);

        if (!sincronizacao.TryGetValue(out SincronizacaoDto? sincronizada, out FalhaSincronizacao? falha))
        {
            await EnviarFalhaAsync(falha, ct);
            return;
        }

        await Send.OkAsync(SincronizarResponse.Ler(sincronizada), ct);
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
                AddError(r => r.Inicio, recusado.Erro.Descricao);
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
