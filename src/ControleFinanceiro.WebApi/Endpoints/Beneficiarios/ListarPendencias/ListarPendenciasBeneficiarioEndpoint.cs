using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Beneficiarios.ListarPendencias;

/// <summary>
/// A fila dos textos de beneficiário das transações gravadas que ainda não são alias, para o usuário cadastrar os aliases
/// pelo lote de beneficiários. Cadastrado o alias, o texto sai da fila, e as compras do cartão dele ganham despesa. A saída
/// numa transferência própria e o aporte numa empresa do usuário não entram na fila.
/// </summary>
public sealed class ListarPendenciasBeneficiarioEndpoint : Endpoint<ListarPendenciasBeneficiarioRequest, ListarPendenciasBeneficiarioResponse>
{
    private readonly IBeneficiarioRepository _beneficiarioRepository;
    private readonly ITransacaoRepository _transacaoRepository;
    private readonly ITransferenciaPropriaRepository _transferenciaPropriaRepository;
    private readonly IEmpresaRepository _empresaRepository;

    public ListarPendenciasBeneficiarioEndpoint(
        IBeneficiarioRepository beneficiarioRepository,
        ITransacaoRepository transacaoRepository,
        ITransferenciaPropriaRepository transferenciaPropriaRepository,
        IEmpresaRepository empresaRepository)
    {
        _beneficiarioRepository = beneficiarioRepository;
        _transacaoRepository = transacaoRepository;
        _transferenciaPropriaRepository = transferenciaPropriaRepository;
        _empresaRepository = empresaRepository;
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
        EmpresasUsuario empresasUsuario = await _empresaRepository.ListarAsync(ct);

        ListarPendenciasBeneficiarioResponse.Pendencia[] pendencias = AliasesBeneficiarioPendentesService
            .ListarPendencias(IdUsuario.From(req.IdUsuario), beneficiarios, saidas, transferenciasProprias, empresasUsuario)
            .Select(ListarPendenciasBeneficiarioResponse.Pendencia.De)
            .ToArray();

        await Send.OkAsync(new ListarPendenciasBeneficiarioResponse(pendencias), ct);
    }
}
