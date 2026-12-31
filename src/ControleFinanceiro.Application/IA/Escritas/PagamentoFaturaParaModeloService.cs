using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using PagamentoAplicado = (
    ControleFinanceiro.Application.IA.Saida.PagamentoFaturaParaModelo ParaModelo,
    ControleFinanceiro.Domain.PagamentosFatura.PagamentosFaturas PagamentosFaturas);

namespace ControleFinanceiro.Application.IA.Escritas;

/// <summary>
/// O pagamento da fatura que o modelo pede, já como tipo de saída, em duas etapas, como no
/// <see cref="VinculoParaModeloService"/>. A regra é a do <see cref="PagamentoFaturaService"/>, aplicada em memória
/// nas duas: a confirmação, chamada depois que o usuário aprova o resumo no cliente, refaz o pagamento do zero e falha se
/// o resumo recalculado não for o que ele aprovou. Só a confirmação inclui o pagamento novo no repositório, e quem commita
/// é a ferramenta dela, quando ela não falhou. Os repositórios enxergam só o usuário atual, então transação ou cartão de
/// outro usuário é tratado como inexistente. A confirmação recusada vai ao log, e a prévia recusada, não.
/// </summary>
public sealed class PagamentoFaturaParaModeloService
{
    private readonly ITransacaoRepository _transacoes;
    private readonly ITransacaoCartaoRepository _transacoesCartao;
    private readonly IDespesaRepository _despesas;
    private readonly ICartaoRepository _cartoes;
    private readonly ITransferenciaPropriaRepository _transferenciasProprias;
    private readonly IEmpresaRepository _empresas;
    private readonly IImportacaoFaturaRepository _importacoesFatura;
    private readonly IPagamentoFaturaRepository _pagamentosFaturas;
    private readonly DespesasMesAppService _despesasMesAppService;
    private readonly ILogger<PagamentoFaturaParaModeloService> _logger;

    public PagamentoFaturaParaModeloService(
        ITransacaoRepository transacoes,
        ITransacaoCartaoRepository transacoesCartao,
        IDespesaRepository despesas,
        ICartaoRepository cartoes,
        ITransferenciaPropriaRepository transferenciasProprias,
        IEmpresaRepository empresas,
        IImportacaoFaturaRepository importacoesFatura,
        IPagamentoFaturaRepository pagamentosFaturas,
        DespesasMesAppService despesasMesAppService,
        ILogger<PagamentoFaturaParaModeloService> logger)
    {
        _transacoes = transacoes;
        _transacoesCartao = transacoesCartao;
        _despesas = despesas;
        _cartoes = cartoes;
        _transferenciasProprias = transferenciasProprias;
        _empresas = empresas;
        _importacoesFatura = importacoesFatura;
        _pagamentosFaturas = pagamentosFaturas;
        _despesasMesAppService = despesasMesAppService;
        _logger = logger;
    }

    /// <param name="idTransacao">Vem do modelo: um id que não é de transação vira erro, e não exceção.</param>
    /// <param name="idCartao">Vem do modelo: um id que não é de cartão vira erro, e não exceção.</param>
    /// <param name="mes">O mês do vencimento da fatura; inválido, vira erro.</param>
    /// <param name="ano">O ano do vencimento da fatura; inválido, vira erro.</param>
    public async Task<PagamentoFaturaParaModelo> PreverAsync(
        Guid idTransacao,
        Guid idCartao,
        int mes,
        int ano,
        CancellationToken cancellationToken)
    {
        return await AplicarAsync(idTransacao, idCartao, mes, ano, cancellationToken)
            .Match(previa => previa.ParaModelo, PagamentoFaturaParaModelo.Falha);
    }

    /// <param name="idTransacao">Vem do modelo: um id que não é de transação vira erro, e não exceção.</param>
    /// <param name="idCartao">Vem do modelo: um id que não é de cartão vira erro, e não exceção.</param>
    /// <param name="mes">O mês do vencimento da fatura; inválido, vira erro.</param>
    /// <param name="ano">O ano do vencimento da fatura; inválido, vira erro.</param>
    /// <param name="resumo">O resumo da prévia que o usuário aprovou, nos argumentos da chamada.</param>
    public async Task<PagamentoFaturaParaModelo> ConfirmarAsync(
        Guid idTransacao,
        Guid idCartao,
        int mes,
        int ano,
        string resumo,
        CancellationToken cancellationToken)
    {
        return await AplicarAsync(idTransacao, idCartao, mes, ano, cancellationToken)
            .Ensure(aplicado => aplicado.ParaModelo.ConfereResumo(resumo), ErrosParaModelo.PagamentoFatura.ResumoDivergente)
            .Tap(aplicado => _pagamentosFaturas.AdicionarAsync(aplicado.PagamentosFaturas.Criados, cancellationToken))
            .Match(
                aplicado => aplicado.ParaModelo,
                erro =>
                {
                    _logger.LogWarning("Confirmação do pagamento da fatura recusada: {Mensagem}", erro.Mensagem);
                    return PagamentoFaturaParaModelo.Falha(erro);
                });
    }

    private async Task<Result<PagamentoAplicado, ErroParaModelo>> AplicarAsync(
        Guid idTransacao,
        Guid idCartao,
        int mes,
        int ano,
        CancellationToken cancellationToken)
    {
        Result<MesReferencia> mesValido = MesReferencia.Criar(mes, ano);
        if (mesValido.IsFailure)
            return ErrosParaModelo.Consulta.MesInvalido;

        Maybe<Transacao> saida = await ObterTransacaoAsync(idTransacao, cancellationToken);
        if (saida.HasNoValue)
            return ErrosParaModelo.Consulta.TransacaoNaoEncontrada;

        Maybe<Cartao> cartao = await ObterCartaoAsync(idCartao, cancellationToken);
        if (cartao.HasNoValue)
            return ErrosParaModelo.Consulta.CartaoNaoEncontrado;

        MesReferencia mesVencimento = mesValido.Value;
        CartoesUsuario cartoesUsuario = await _cartoes.ListarAsync(cancellationToken);
        FaturaCartao fatura = FaturaCartao.DoCartao(cartao.Value.Id, cartoesUsuario, mesVencimento);
        IReadOnlyList<ImportacaoFatura> importacoesFaturasMes = await _importacoesFatura.ListarEmAsync(mesVencimento, cancellationToken);
        Maybe<Despesa> despesaQueUsaATransacao = await _despesas.ObterQueUsaAsync(saida.Value, cancellationToken);
        PagamentosFaturas pagamentosFaturas = await _pagamentosFaturas.ListarAsync(cancellationToken);
        TransferenciasProprias transferenciasProprias = await _transferenciasProprias.ListarAsync(cancellationToken);
        EmpresasUsuario empresasUsuario = await _empresas.ListarAsync(cancellationToken);

        Result<PagamentoFatura, Erro> pagamento = PagamentoFaturaService.Pagar(
            saida.Value,
            fatura,
            importacoesFaturasMes,
            despesaQueUsaATransacao,
            pagamentosFaturas,
            transferenciasProprias,
            empresasUsuario);
        if (pagamento.IsFailure)
            return ErrosParaModelo.De(pagamento.Error);

        DespesasMes despesasMes = await _despesasMesAppService.ListarAsync(mesVencimento, pagamentosFaturas, cancellationToken);
        IReadOnlyList<TransacaoCartao> estornosSemCobranca = await ListarEstornosSemCobrancaAsync(saida.Value.IdUsuario, fatura, cancellationToken);

        return (PagamentoFaturaParaModelo.De(saida.Value, cartao.Value, despesasMes, estornosSemCobranca), pagamentosFaturas);
    }

    private async Task<IReadOnlyList<TransacaoCartao>> ListarEstornosSemCobrancaAsync(
        IdUsuario idUsuario,
        FaturaCartao fatura,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<TransacaoCartao> transacoes = await _transacoesCartao.ListarFaturaEmAsync(fatura.Vencimento.Mes, cancellationToken);
        IdTransacao[] idsCompras = transacoes
            .Where(transacao => transacao.EhSaida)
            .Select(transacao => transacao.Id)
            .ToArray();
        IReadOnlyList<Despesa> despesasCobradas = await _despesas.ListarCobradasPorAsync(idsCompras, cancellationToken);

        return ConciliacaoEstornosService.ListarEstornosSemCobranca(idUsuario, fatura, transacoes, despesasCobradas);
    }

    private async Task<Maybe<Transacao>> ObterTransacaoAsync(Guid idTransacao, CancellationToken cancellationToken)
    {
        if (!IdTransacao.TryFrom(idTransacao, out IdTransacao id))
            return Maybe<Transacao>.None;

        return await _transacoes.ObterAsync(id, cancellationToken);
    }

    private async Task<Maybe<Cartao>> ObterCartaoAsync(Guid idCartao, CancellationToken cancellationToken)
    {
        if (!IdCartao.TryFrom(idCartao, out IdCartao id))
            return Maybe<Cartao>.None;

        return await _cartoes.ObterAsync(id, cancellationToken);
    }
}
