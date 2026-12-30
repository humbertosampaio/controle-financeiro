using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Empresas.ListarMovimentosDoMes;

/// <summary>
/// As transações do mês que vieram das empresas do usuário ou foram para elas, cada uma com a empresa e o que representa.
/// São reconhecidas na hora: um alias novo muda também os meses já importados.
/// </summary>
public sealed class ListarMovimentosEmpresaDoMesEndpoint
    : Endpoint<ListarMovimentosEmpresaDoMesRequest, ListarMovimentosEmpresaDoMesResponse>
{
    private readonly IEmpresaRepository _empresaRepository;
    private readonly ITransacaoContaRepository _transacaoContaRepository;
    private readonly IDespesaRepository _despesaRepository;
    private readonly IPagamentoFaturaRepository _pagamentoFaturaRepository;
    private readonly ITransferenciaPropriaRepository _transferenciaPropriaRepository;

    public ListarMovimentosEmpresaDoMesEndpoint(
        IEmpresaRepository empresaRepository,
        ITransacaoContaRepository transacaoContaRepository,
        IDespesaRepository despesaRepository,
        IPagamentoFaturaRepository pagamentoFaturaRepository,
        ITransferenciaPropriaRepository transferenciaPropriaRepository)
    {
        _empresaRepository = empresaRepository;
        _transacaoContaRepository = transacaoContaRepository;
        _despesaRepository = despesaRepository;
        _pagamentoFaturaRepository = pagamentoFaturaRepository;
        _transferenciaPropriaRepository = transferenciaPropriaRepository;
    }

    public override void Configure()
    {
        Get("usuarios/{idUsuario}/empresas/movimentos");
        AllowAnonymous();
    }

    public override async Task HandleAsync(ListarMovimentosEmpresaDoMesRequest req, CancellationToken ct)
    {
        MesReferencia mesReferencia = (MesReferencia)(req.Mes, req.Ano);
        EmpresasUsuario empresasUsuario = await _empresaRepository.ListarAsync(ct);
        IReadOnlyList<TransacaoConta> transacoesConta = await _transacaoContaRepository.ListarDoMesAsync(mesReferencia, ct);
        IReadOnlyList<Despesa> despesasPagas = await _despesaRepository.ListarQueUsamAsync(transacoesConta, ct);
        PagamentosFaturas pagamentosFaturas = await _pagamentoFaturaRepository.ListarAsync(ct);
        TransferenciasProprias transferencias = await _transferenciaPropriaRepository.ListarAsync(ct);

        Dictionary<IdTransacao, TransacaoConta> transacoesPorId = transacoesConta.ToDictionary(t => t.Id);

        ListarMovimentosEmpresaDoMesResponse.Movimento[] movimentosResponse = MovimentosEmpresaService
            .Listar(empresasUsuario, transacoesConta, despesasPagas, pagamentosFaturas, transferencias)
            .Select(m => (Empresa: empresasUsuario[m.IdEmpresa], m.Tipo, Transacao: transacoesPorId[m.IdTransacao]))
            .OrderBy(m => m.Transacao.Data)
            .ThenBy(m => m.Transacao.Id)
            .Select(m => new ListarMovimentosEmpresaDoMesResponse.Movimento(
                m.Empresa.Id,
                m.Empresa.RazaoSocial,
                m.Tipo,
                Ler(m.Transacao)))
            .ToArray();

        await Send.OkAsync(
            new ListarMovimentosEmpresaDoMesResponse(movimentosResponse),
            ct);
    }

    private static ListarMovimentosEmpresaDoMesResponse.Transacao Ler(TransacaoConta transacao) =>
        new(transacao.Id, transacao.IdConta, transacao.Data, transacao.Valor, transacao.Descricao, transacao.Contraparte);
}
