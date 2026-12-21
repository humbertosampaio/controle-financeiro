using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Importacoes.Sincronizar;

/// <summary>
/// Sincroniza com o Open Finance o extrato de cada conta das conexões configuradas, pelo
/// <see cref="SincronizacaoOpenFinanceAppService"/>, cada conta no seu commit. A conta recusada vai no corpo do 200, com
/// o código e a mensagem, e as outras são gravadas. Quando a listagem das conexões falha, nada é gravado: 503 se a fonte
/// está fora do ar, 502 se ela recusou o pedido ou respondeu algo que a leitura não entende.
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
        Result<SincronizacaoDto, FalhaOpenFinance> sincronizacao =
            await _sincronizacaoOpenFinanceAppService.SincronizarAsync(IdUsuario.From(req.IdUsuario), ct);

        if (!sincronizacao.TryGetValue(out SincronizacaoDto? sincronizada, out FalhaOpenFinance? falha))
        {
            await EnviarFalhaAsync(falha, ct);
            return;
        }

        await Send.OkAsync(SincronizarResponse.Ler(sincronizada), ct);
    }

    private async Task EnviarFalhaAsync(FalhaOpenFinance falha, CancellationToken ct)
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
