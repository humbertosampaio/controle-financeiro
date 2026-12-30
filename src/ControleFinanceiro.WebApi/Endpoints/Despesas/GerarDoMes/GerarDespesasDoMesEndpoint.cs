using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.GerarDoMes;

/// <summary>
/// Gera as despesas do mês a partir das recorrentes do usuário vigentes nele. Só cria as que faltam: chamar de novo para o mesmo mês
/// não duplica nada. Para a recorrente no crédito cuja fatura do mês já foi importada, não cria: liga a ela a despesa da única
/// compra que pode ser a dela e conta as que o usuário precisa confirmar.
/// </summary>
public sealed class GerarDespesasDoMesEndpoint : Endpoint<GerarDespesasDoMesRequest, GerarDespesasDoMesResponse>
{
    private readonly IUsuarioAtual _usuarioAtual;
    private readonly IDespesaRecorrenteRepository _despesaRecorrenteRepository;
    private readonly ICartaoRepository _cartaoRepository;
    private readonly IDespesaRepository _despesaRepository;
    private readonly IImportacaoFaturaRepository _importacaoFaturaRepository;
    private readonly IUnitOfWork _unitOfWork;

    public GerarDespesasDoMesEndpoint(
        IUsuarioAtual usuarioAtual,
        IDespesaRecorrenteRepository despesaRecorrenteRepository,
        ICartaoRepository cartaoRepository,
        IDespesaRepository despesaRepository,
        IImportacaoFaturaRepository importacaoFaturaRepository,
        IUnitOfWork unitOfWork)
    {
        _usuarioAtual = usuarioAtual;
        _despesaRecorrenteRepository = despesaRecorrenteRepository;
        _cartaoRepository = cartaoRepository;
        _despesaRepository = despesaRepository;
        _importacaoFaturaRepository = importacaoFaturaRepository;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Post("usuarios/{idUsuario}/despesas/geracoes");
        AllowAnonymous();
    }

    public override async Task HandleAsync(GerarDespesasDoMesRequest req, CancellationToken ct)
    {
        MesReferencia mesReferencia = (MesReferencia)(req.Mes, req.Ano);
        IReadOnlyList<DespesaRecorrente> recorrentes = await _despesaRecorrenteRepository.ListarAsync(ct);
        CartoesUsuario cartoes = await _cartaoRepository.ListarAsync(ct);
        IReadOnlyList<Despesa> despesasDoMes = await _despesaRepository.ListarGravadasDoMesAsync(mesReferencia, ct);
        IReadOnlyList<ImportacaoFatura> importacoesFaturaMes = await _importacaoFaturaRepository.ListarEmAsync(mesReferencia, ct);

        // A geração só falharia com uma recorrente no crédito sem cartão, que a factory da recorrente não deixa nascer.
        GeracaoDespesasDoMes geracao = GeracaoDespesasDoMesService
            .GerarParaMes(_usuarioAtual.Id, recorrentes, cartoes, despesasDoMes, importacoesFaturaMes, mesReferencia)
            .Value;

        await _despesaRepository.AdicionarAsync(geracao.Geradas, ct);
        await _unitOfWork.CommitAsync(ct);

        await Send.OkAsync(
            new GerarDespesasDoMesResponse(
                geracao.Geradas.Count,
                geracao.Ligadas.Count,
                geracao.AConfirmar.Count,
                geracao.SemCompra.Count,
                JaExistentes: geracao.JaComDespesa.Count),
            ct);
    }
}
