using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.Balanco;
using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.IA.Leituras;

/// <summary>
/// As leituras que vão ao modelo, já como tipos de saída: quem fala com o modelo chama este serviço e não toca nos
/// agregados. Os repositórios enxergam só o usuário atual. O mês vem do modelo e pode ser inválido: a falha volta no
/// envelope, com mensagem fixa, e não como exceção.
/// </summary>
public sealed class LeituraParaModeloService
{
    private readonly ITransacaoRepository _transacoes;
    private readonly IDespesaRecorrenteRepository _recorrentes;
    private readonly IUsuarioRepository _usuarios;
    private readonly IUsuarioAtual _usuarioAtual;
    private readonly ICartaoRepository _cartoes;
    private readonly DespesasMesAppService _despesasMesAppService;
    private readonly BalancoMensalAppService _balancoMensalAppService;
    private readonly CandidatosPagamentoFaturaAppService _candidatosPagamentoFaturaAppService;

    public LeituraParaModeloService(
        ITransacaoRepository transacoes,
        IDespesaRecorrenteRepository recorrentes,
        IUsuarioRepository usuarios,
        IUsuarioAtual usuarioAtual,
        ICartaoRepository cartoes,
        DespesasMesAppService despesasMesAppService,
        BalancoMensalAppService balancoMensalAppService,
        CandidatosPagamentoFaturaAppService candidatosPagamentoFaturaAppService)
    {
        _transacoes = transacoes;
        _recorrentes = recorrentes;
        _usuarios = usuarios;
        _usuarioAtual = usuarioAtual;
        _cartoes = cartoes;
        _despesasMesAppService = despesasMesAppService;
        _balancoMensalAppService = balancoMensalAppService;
        _candidatosPagamentoFaturaAppService = candidatosPagamentoFaturaAppService;
    }

    public async Task<TransacoesDoMesParaModelo> ListarTransacoesAsync(int mes, int ano, CancellationToken cancellationToken)
    {
        Result<MesReferencia> mesValido = MesReferencia.Criar(mes, ano);
        if (mesValido.IsFailure)
            return TransacoesDoMesParaModelo.Falha(ErrosParaModelo.Consulta.MesInvalido);

        MesReferencia mesReferencia = mesValido.Value;

        IReadOnlyList<Transacao> transacoes = await _transacoes.ListarDoMesAsync(mesReferencia, cancellationToken);

        return TransacoesDoMesParaModelo.De(
            mesReferencia,
            transacoes.Select(transacao => transacao.ParaModelo()).ToArray());
    }

    /// <summary>
    /// As despesas recorrentes do usuário vigentes no mês, cada uma com a despesa dela nele, gravada ou só prevista. A que ainda
    /// não é vigente só entra se tiver despesa gravada no mês. A despesa a conferir vem indicada. Nada é gravado.
    /// </summary>
    public async Task<DespesasFixasDoMesParaModelo> ListarDespesasFixasAsync(int mes, int ano, CancellationToken cancellationToken)
    {
        Result<MesReferencia> mesValido = MesReferencia.Criar(mes, ano);
        if (mesValido.IsFailure)
            return DespesasFixasDoMesParaModelo.Falha(ErrosParaModelo.Consulta.MesInvalido);

        MesReferencia mesReferencia = mesValido.Value;

        IReadOnlyList<DespesaRecorrente> recorrentes = await _recorrentes.ListarAsync(cancellationToken);
        DespesasMes despesasMes = await _despesasMesAppService.ListarAsync(mesReferencia, cancellationToken);

        // O Join ignora a chave nula, que é a da despesa sem recorrente.
        return DespesasFixasDoMesParaModelo.De(
            mesReferencia,
            recorrentes
                .Join(
                    despesasMes,
                    recorrente => recorrente.Id,
                    despesaMes => despesaMes.Despesa.IdDespesaRecorrente,
                    (recorrente, despesaMes) => recorrente.ParaModelo(despesaMes))
                .ToArray());
    }

    /// <summary>
    /// O balanço do mês pelo que entrou nas contas e pelos pagamentos das despesas do mês, gravadas e previstas, inclusive a
    /// parcela da parcelada que cai nele. A despesa a conferir que não está gravada fica de fora. Só totais: nem quem pagou nem
    /// as transações vão ao modelo. O usuário é conferido, para um id errado não devolver um balanço zerado.
    /// </summary>
    public async Task<BalancoMensalParaModelo> ObterBalancoAsync(int mes, int ano, CancellationToken cancellationToken)
    {
        Result<MesReferencia> mesValido = MesReferencia.Criar(mes, ano);
        if (mesValido.IsFailure)
            return BalancoMensalParaModelo.Falha(ErrosParaModelo.Consulta.MesInvalido);

        MesReferencia mesReferencia = mesValido.Value;

        Maybe<Usuario> usuario = await _usuarios.ObterPorIdAsync(_usuarioAtual.Id, cancellationToken);
        if (usuario.HasNoValue)
            return BalancoMensalParaModelo.Falha(ErrosParaModelo.Consulta.UsuarioNaoEncontrado);

        BalancoMensal balanco = await _balancoMensalAppService.ObterAsync(mesReferencia, cancellationToken);

        return balanco.ParaModelo();
    }

    /// <summary>
    /// Todos os cartões do usuário, com o final, para o usuário reconhecer o cartão, e nunca o número inteiro: o modelo
    /// escolhe o da fatura pelo banco e pelos dias.
    /// </summary>
    public async Task<CartoesParaModelo> ListarCartoesAsync(CancellationToken cancellationToken)
    {
        CartoesUsuario cartoes = await _cartoes.ListarAsync(cancellationToken);

        return CartoesParaModelo.De(cartoes.Select(cartao => cartao.ParaModelo()).ToArray());
    }

    /// <summary>
    /// As saídas da conta que provavelmente pagaram as faturas que vencem no mês, sem que esse pagamento esteja registrado, pela
    /// <see cref="CandidatosPagamentoFaturaAppService.ListarCandidatosMesVencimentoAsync"/>. Nada é gravado.
    /// </summary>
    public async Task<CandidatosPagamentoFaturaParaModelo> ListarCandidatosPagamentoFaturaAsync(int mes, int ano, CancellationToken cancellationToken)
    {
        Result<MesReferencia> mesValido = MesReferencia.Criar(mes, ano);
        if (mesValido.IsFailure)
            return CandidatosPagamentoFaturaParaModelo.Falha(ErrosParaModelo.Consulta.MesInvalido);

        MesReferencia mesVencimento = mesValido.Value;

        IReadOnlyList<CandidatoPagamentoFaturaDto> candidatos = await _candidatosPagamentoFaturaAppService.ListarCandidatosMesVencimentoAsync(mesVencimento, cancellationToken);

        return CandidatosPagamentoFaturaParaModelo.De(
            mesVencimento,
            candidatos.Select(candidatoDto => candidatoDto.ParaModelo()).ToArray());
    }
}
