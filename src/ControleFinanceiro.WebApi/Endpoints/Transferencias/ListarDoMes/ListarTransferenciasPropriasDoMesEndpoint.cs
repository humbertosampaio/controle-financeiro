using ControleFinanceiro.Application.Transferencias;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Transferencias.ListarDoMes;

/// <summary>
/// As transferências entre contas próprias do usuário num mês: as vigentes, os candidatos que a regra não decide sozinha e as
/// que o usuário desfez. O mês é o da saída: a entrada pode cair no mês vizinho.
/// </summary>
public sealed class ListarTransferenciasPropriasDoMesEndpoint
    : Endpoint<ListarTransferenciasPropriasDoMesRequest, ListarTransferenciasPropriasDoMesResponse>
{
    private readonly ITransferenciaPropriaRepository _transferenciaPropriaRepository;
    private readonly ITransacaoContaRepository _transacaoContaRepository;
    private readonly CandidatosTransferenciaPropriaAppService _candidatosTransferenciaPropriaAppService;

    public ListarTransferenciasPropriasDoMesEndpoint(
        ITransferenciaPropriaRepository transferenciaPropriaRepository,
        ITransacaoContaRepository transacaoContaRepository,
        CandidatosTransferenciaPropriaAppService candidatosTransferenciaPropriaAppService)
    {
        _transferenciaPropriaRepository = transferenciaPropriaRepository;
        _transacaoContaRepository = transacaoContaRepository;
        _candidatosTransferenciaPropriaAppService = candidatosTransferenciaPropriaAppService;
    }

    public override void Configure()
    {
        Get("transferencias-proprias");
    }

    public override async Task HandleAsync(ListarTransferenciasPropriasDoMesRequest req, CancellationToken ct)
    {
        MesReferencia mesReferencia = (MesReferencia)(req.Mes, req.Ano);
        TransferenciasProprias transferencias = await _transferenciaPropriaRepository.ListarAsync(ct);
        IReadOnlyList<TransacaoConta> transacoesConta = await _transacaoContaRepository.ListarAsync(ct);
        Dictionary<IdTransacao, TransacaoConta> transacoesPorId = transacoesConta.ToDictionary(t => t.Id);

        await Send.OkAsync(
            new ListarTransferenciasPropriasDoMesResponse(
                LerTransferenciasMes(transferencias.Where(t => t.EhVigente), transacoesPorId, mesReferencia),
                await ListarCandidatosInconclusivosAsync(mesReferencia, ct),
                LerTransferenciasMes(transferencias.Desfeitas, transacoesPorId, mesReferencia)),
            ct);
    }

    private static ListarTransferenciasPropriasDoMesResponse.TransferenciaPropria[] LerTransferenciasMes(
        IEnumerable<TransferenciaPropria> transferencias,
        Dictionary<IdTransacao, TransacaoConta> transacoesPorId,
        MesReferencia mesReferencia)
    {
        return transferencias
            .Select(t => (t.Id, Saida: transacoesPorId[t.IdSaida], Entrada: transacoesPorId[t.IdEntrada]))
            .Where(t => mesReferencia.Contem(t.Saida.Data))
            .OrderBy(t => t.Saida.Data)
            .ThenBy(t => t.Entrada.Data)
            .Select(t => new ListarTransferenciasPropriasDoMesResponse.TransferenciaPropria(
                t.Id,
                t.Saida.ValorAbsoluto,
                Ler(t.Saida),
                Ler(t.Entrada)))
            .ToArray();
    }

    private async Task<ListarTransferenciasPropriasDoMesResponse.Candidato[]> ListarCandidatosInconclusivosAsync(
        MesReferencia mesReferencia,
        CancellationToken ct)
    {
        IReadOnlyList<CandidatoTransferenciaPropriaDto> candidatos = await _candidatosTransferenciaPropriaAppService.ListarAsync(ct);

        return candidatos
            .Where(c => !c.Candidato.EhConclusivo)
            .Where(c => mesReferencia.Contem(c.Saida.Data))
            .OrderBy(c => c.Saida.Data)
            .ThenBy(c => c.Entrada.Data)
            .Select(c => new ListarTransferenciasPropriasDoMesResponse.Candidato(
                c.Saida.ValorAbsoluto,
                Ler(c.Saida),
                Ler(c.Entrada),
                c.Candidato.EhParUnico,
                c.Candidato.Prova.EvidenciaSaida,
                c.Candidato.Prova.EvidenciaEntrada,
                c.Candidato.TemMesmaData))
            .ToArray();
    }

    private static ListarTransferenciasPropriasDoMesResponse.Transacao Ler(TransacaoConta transacao) =>
        new(transacao.Id, transacao.IdConta, transacao.Data, transacao.Descricao, transacao.Contraparte.Texto);
}
