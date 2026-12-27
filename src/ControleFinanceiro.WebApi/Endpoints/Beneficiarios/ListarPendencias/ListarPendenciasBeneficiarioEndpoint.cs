using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Beneficiarios.ListarPendencias;

/// <summary>
/// A fila dos textos de beneficiário das transações gravadas que ainda não são alias, para o usuário cadastrar os aliases
/// pelo lote de beneficiários. Cadastrado o alias, o texto sai da fila, e as compras do cartão dele ganham despesa. A saída
/// numa transferência própria não entra na fila.
/// </summary>
public sealed class ListarPendenciasBeneficiarioEndpoint : Endpoint<ListarPendenciasBeneficiarioRequest, ListarPendenciasBeneficiarioResponse>
{
    private readonly IBeneficiarioRepository _beneficiarioRepository;
    private readonly ITransacaoRepository _transacaoRepository;
    private readonly ITransferenciaPropriaRepository _transferenciaPropriaRepository;

    public ListarPendenciasBeneficiarioEndpoint(
        IBeneficiarioRepository beneficiarioRepository,
        ITransacaoRepository transacaoRepository,
        ITransferenciaPropriaRepository transferenciaPropriaRepository)
    {
        _beneficiarioRepository = beneficiarioRepository;
        _transacaoRepository = transacaoRepository;
        _transferenciaPropriaRepository = transferenciaPropriaRepository;
    }

    public override void Configure()
    {
        Get("usuarios/{idUsuario}/beneficiarios/pendencias");
        AllowAnonymous();
    }

    public override async Task HandleAsync(ListarPendenciasBeneficiarioRequest req, CancellationToken ct)
    {
        IReadOnlyList<Beneficiario> beneficiarios = await _beneficiarioRepository.ListarAsync(ct);
        IReadOnlyList<Transacao> saidas = await _transacaoRepository.ListarSaidasSemBeneficiarioAsync(ct);
        TransferenciasProprias transferenciasProprias = await _transferenciaPropriaRepository.ListarAsync(ct);

        ListarPendenciasBeneficiarioResponse.Pendencia[] pendencias = AliasesBeneficiarioPendentesService
            .ListarPendencias(IdUsuario.From(req.IdUsuario), beneficiarios, saidas, transferenciasProprias)
            .Select(ListarPendenciasBeneficiarioResponse.Pendencia.De)
            .ToArray();

        await Send.OkAsync(new ListarPendenciasBeneficiarioResponse(pendencias), ct);
    }
}
