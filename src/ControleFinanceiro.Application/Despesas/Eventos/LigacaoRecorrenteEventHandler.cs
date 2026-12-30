using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Despesas.Eventos;
using ControleFinanceiro.Domain.Usuarios;
using Microsoft.Extensions.Logging;

namespace ControleFinanceiro.Application.Despesas.Eventos;

/// <summary>
/// Liga as compras das faturas já importadas quando uma recorrente é cadastrada ou muda de início, de margem ou de
/// valor, pelo <see cref="LigacaoRecorrenteAppService"/>. A ligação considera todas as recorrentes do usuário, e não só a do
/// evento, porque a compra que serve a duas não pode ser ligada. O log leva só as contagens.
/// </summary>
public sealed class LigacaoRecorrenteEventHandler
    : IEventHandler<DespesaRecorrenteCadastradaEvent>,
        IEventHandler<InicioRecorrenteAlteradoEvent>,
        IEventHandler<MargemRecorrenteAlteradaEvent>,
        IEventHandler<ValorRecorrenteAlteradoEvent>
{
    private readonly LigacaoRecorrenteAppService _ligacaoRecorrenteAppService;
    private readonly ILogger<LigacaoRecorrenteEventHandler> _logger;

    public LigacaoRecorrenteEventHandler(
        LigacaoRecorrenteAppService ligacaoRecorrenteAppService,
        ILogger<LigacaoRecorrenteEventHandler> logger)
    {
        _ligacaoRecorrenteAppService = ligacaoRecorrenteAppService;
        _logger = logger;
    }

    public Task HandleAsync(DespesaRecorrenteCadastradaEvent evento, CancellationToken ct) => LigarAsync(evento.IdUsuario, ct);

    public Task HandleAsync(InicioRecorrenteAlteradoEvent evento, CancellationToken ct) => LigarAsync(evento.IdUsuario, ct);

    public Task HandleAsync(MargemRecorrenteAlteradaEvent evento, CancellationToken ct) => LigarAsync(evento.IdUsuario, ct);

    public Task HandleAsync(ValorRecorrenteAlteradoEvent evento, CancellationToken ct) => LigarAsync(evento.IdUsuario, ct);

    private async Task LigarAsync(IdUsuario idUsuario, CancellationToken ct)
    {
        LigacaoRecorrenteDto ligacao = await _ligacaoRecorrenteAppService.RegistrarEstornosELigarAsync(idUsuario, despesasNovas: [], ct);

        _logger.LogInformation(
            "Ligação às despesas recorrentes: {EstornosComCobranca} estornos com cobrança, {Ligadas} compras ligadas.",
            ligacao.EstornosComCobranca,
            ligacao.ComprasLigadas);
    }
}
