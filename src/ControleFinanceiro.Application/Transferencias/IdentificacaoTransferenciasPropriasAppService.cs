using ControleFinanceiro.Domain.Transferencias;

namespace ControleFinanceiro.Application.Transferencias;

/// <summary>
/// Registra as transferências entre contas próprias que a regra decide sozinha, entre todas as transações de conta já
/// gravadas do usuário atual. Só cria transferências, sem gravar, e chamar de novo não repete as que já existem.
/// </summary>
public sealed class IdentificacaoTransferenciasPropriasAppService
{
    private readonly CandidatosTransferenciaPropriaAppService _candidatosTransferenciaPropriaAppService;
    private readonly ITransferenciaPropriaRepository _transferenciaPropriaRepository;

    public IdentificacaoTransferenciasPropriasAppService(
        CandidatosTransferenciaPropriaAppService candidatosTransferenciaPropriaAppService,
        ITransferenciaPropriaRepository transferenciaPropriaRepository)
    {
        _candidatosTransferenciaPropriaAppService = candidatosTransferenciaPropriaAppService;
        _transferenciaPropriaRepository = transferenciaPropriaRepository;
    }

    public async Task<IdentificacaoTransferenciasPropriasDto> IdentificarAsync(CancellationToken ct)
    {
        IReadOnlyList<CandidatoTransferenciaPropriaDto> candidatos = await _candidatosTransferenciaPropriaAppService.ListarAsync(ct);
        TransferenciasProprias transferencias = await _transferenciaPropriaRepository.ListarAsync(ct);

        IReadOnlyList<TransferenciaPropria> transferenciasRegistradas = transferencias
            .RegistrarConclusivas(candidatos.Select(c => c.Candidato).ToArray());
        await _transferenciaPropriaRepository.AdicionarAsync(transferenciasRegistradas, ct);

        return new IdentificacaoTransferenciasPropriasDto(
            transferenciasRegistradas.Count,
            candidatos.Count - transferenciasRegistradas.Count);
    }
}
