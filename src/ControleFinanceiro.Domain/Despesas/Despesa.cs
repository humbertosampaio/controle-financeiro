using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Despesas;

[ValueObject]
public readonly partial struct IdDespesa
{
    private static Validation Validate(Guid input) => Id.Validar(input);
}

public abstract class Despesa : AggregateRoot<IdDespesa>, IPertenceAoUsuario
{
    private readonly List<VinculoDesfeito> _vinculosDesfeitos = [];

    public IdUsuario IdUsuario { get; protected set; }
    public IdBeneficiario IdBeneficiario { get; protected set; }
    public TextoObrigatorio Descricao { get; protected set; } = null!;
    public IdCategoriaDespesa? IdCategoria { get; protected set; }
    public DateOnly DataOcorrencia { get; protected set; }
    public FormaPagamento FormaPagamento { get; protected set; } = null!;

    /// <summary>A recorrente que gerou a despesa, ou nulo quando ela não veio de uma.</summary>
    public IdDespesaRecorrente? IdDespesaRecorrente { get; protected set; }

    /// <summary>As transações cujo vínculo com esta despesa foi desfeito e não foi refeito à mão.</summary>
    public IReadOnlyList<VinculoDesfeito> VinculosDesfeitos => _vinculosDesfeitos.AsReadOnly();

    protected Despesa()
    {
    }

    protected Despesa(
        IdDespesa id,
        IdUsuario idUsuario,
        IdBeneficiario idBeneficiario,
        TextoObrigatorio descricao,
        IdCategoriaDespesa? idCategoria,
        DateOnly dataOcorrencia,
        FormaPagamento formaPagamento,
        IdDespesaRecorrente? idDespesaRecorrente)
            : base(id)
    {
        IdUsuario = idUsuario;
        IdBeneficiario = idBeneficiario;
        Descricao = descricao;
        IdCategoria = idCategoria;
        DataOcorrencia = dataOcorrencia;
        FormaPagamento = formaPagamento;
        IdDespesaRecorrente = idDespesaRecorrente;
    }

    /// <summary>Interno porque só o <see cref="Services.AlteracaoCategoriaDespesaService"/> confere de quem é a categoria.</summary>
    internal void AlterarCategoria(IdCategoriaDespesa idCategoria) => IdCategoria = idCategoria;

    /// <summary>O pagamento que cai no mês de referência, ou nada quando a despesa não tem pagamento nele.</summary>
    public abstract Maybe<Pagamento> PagamentoDoMes(MesReferencia mesReferencia);

    /// <summary>
    /// O valor que vale para o pagamento do mês: o efetivo quando pago, o cobrado quando a fatura o cobrou, senão o
    /// projetado. Nada quando a despesa não tem pagamento no mês.
    /// </summary>
    public abstract Maybe<ReaisPositivo> ValorVigenteDoMes(MesReferencia mesReferencia);

    /// <summary>
    /// O pagamento da despesa ou da parcela que a compra do cartão cobrou, ou nada quando ela não cobrou nenhum desta
    /// despesa. A simples não é cobrada: a saída a paga direto.
    /// </summary>
    public abstract Maybe<Pagamento> PagamentoCobradoPor(IdTransacao idTransacao);

    /// <summary>Os pagamentos desta despesa que a transação realizou, vazio quando ela não pagou nenhum.</summary>
    public abstract IReadOnlyList<Pagamento> PagamentosRealizadosPor(IdTransacao idTransacao);

    /// <summary>Verdadeiro quando a transação pagou um pagamento desta despesa ou, sendo compra do cartão, a cobrou.</summary>
    public bool UsaTransacao(IdTransacao idTransacao) =>
        PagamentosRealizadosPor(idTransacao).Count > 0 || PagamentoCobradoPor(idTransacao).HasValue;

    /// <summary>
    /// Verdadeiro quando o pagamento do mês está pendente e nenhuma compra do cartão o cobrou: falta a transação que liga
    /// a despesa ao extrato. A despesa cobrada e pendente só da fatura já tem a dela.
    /// </summary>
    public bool AguardaVinculo(MesReferencia mesReferencia)
    {
        return PagamentoDoMes(mesReferencia).Map(p => p.EstaPendente).GetValueOrDefault(defaultValue: false)
            && !FoiCobradaEm(mesReferencia);
    }

    /// <summary>Verdadeiro quando uma compra do cartão cobrou o pagamento que cai no mês.</summary>
    protected abstract bool FoiCobradaEm(MesReferencia mesReferencia);

    /// <summary>
    /// Verdadeiro quando a despesa passa pela conciliação da despesa prevista: a gerada pela recorrente nasce pendente, à
    /// espera do vínculo com a transação do extrato, que o agente sugere. A lançada avulsa também pode ganhar vínculo (a
    /// adiada cobrada depois por uma compra), mas fica fora, assim como as parcelas, que a conciliação automática vincula.
    /// </summary>
    public bool PassaPelaConciliacao => IdDespesaRecorrente is not null;

    /// <summary>
    /// A transação vinculada à despesa prevista pela recorrente: a saída que pagou a simples ou a compra que cobrou a
    /// adiada. Nada quando a despesa não <see cref="PassaPelaConciliacao"/> ou ainda não tem vínculo.
    /// </summary>
    public Maybe<IdTransacao> TransacaoConciliada => PassaPelaConciliacao ? TransacaoVinculada : Maybe<IdTransacao>.None;

    /// <summary>
    /// Verdadeiro quando a conciliação da despesa prevista já a vinculou a uma transação (<see cref="TransacaoConciliada"/>).
    /// </summary>
    public bool FoiConciliada => TransacaoConciliada.HasValue;

    /// <summary>
    /// A transação vinculada à despesa inteira, viesse ela ou não de uma recorrente. A parcelada, vinculada parcela a
    /// parcela, não tem uma só.
    /// </summary>
    protected abstract Maybe<IdTransacao> TransacaoVinculada { get; }

    /// <summary>Verdadeiro quando a transação é a <see cref="TransacaoConciliada"/> da despesa.</summary>
    public bool UsaTransacaoConciliada(IdTransacao idTransacao) => TransacaoConciliada == idTransacao;

    /// <summary>
    /// Verdadeiro quando a despesa usa a transação por outro caminho que não o vínculo da despesa prevista: o pagamento
    /// da fatura, a cobrança de uma parcela ou o vínculo da despesa lançada avulsa.
    /// </summary>
    public bool UsaTransacaoForaConciliacao(IdTransacao idTransacao) => UsaTransacao(idTransacao) && !UsaTransacaoConciliada(idTransacao);

    /// <summary>Verdadeiro quando a despesa tem um pagamento que cai no mês de referência.</summary>
    public bool TemPagamentoNoMes(MesReferencia mesReferencia) => PagamentoDoMes(mesReferencia).HasValue;

    /// <summary>
    /// O <see cref="AguardaVinculo"/> do mês como se a conciliação da despesa prevista não tivesse acontecido: verdadeiro
    /// também quando a despesa <see cref="TemPagamentoNoMes"/> e <see cref="FoiConciliada"/>.
    /// </summary>
    public bool AguardaVinculoReaberto(MesReferencia mesReferencia) =>
        AguardaVinculo(mesReferencia) || (TemPagamentoNoMes(mesReferencia) && FoiConciliada);

    /// <summary>Verdadeiro quando o vínculo da transação com esta despesa foi desfeito, e só um vínculo manual o refaz.</summary>
    public bool VinculoFoiDesfeito(IdTransacao idTransacao) => _vinculosDesfeitos.Contains((VinculoDesfeito)idTransacao);

    /// <summary>
    /// Vincula a transação à despesa. O vínculo já desfeito falha com <see cref="ErroVinculoDesfeito"/>, a não ser que quem
    /// chama o refaça: aí ele deixa de constar como desfeito. Na falha, nada muda.
    /// </summary>
    /// <param name="vincularCore">O passo da filha: o pagamento da simples ou a cobrança da despesa do cartão.</param>
    protected Result<VinculoTransacao, Erro> Vincular(
        IdTransacao idTransacao,
        bool refazerVinculoDesfeito,
        Func<UnitResult<Erro>> vincularCore)
    {
        bool vinculoFoiDesfeito = VinculoFoiDesfeito(idTransacao);
        if (vinculoFoiDesfeito && !refazerVinculoDesfeito)
            return ErroVinculoDesfeito.Instancia;

        return vincularCore()
            .Tap(() => _vinculosDesfeitos.Remove((VinculoDesfeito)idTransacao))
            .Map(() => new VinculoTransacao(RefezVinculoDesfeito: vinculoFoiDesfeito));
    }

    /// <summary>
    /// Desfaz o vínculo da transação com a despesa e o registra como desfeito, para que nada o refaça sozinho. Na falha,
    /// não registra. Interno porque só o <see cref="Services.VinculoTransacaoService"/> confere a origem da transação.
    /// </summary>
    internal UnitResult<Erro> DesfazerVinculo(IdTransacao idTransacao) =>
        DesfazerVinculoCore(idTransacao).Tap(() => _vinculosDesfeitos.Add((VinculoDesfeito)idTransacao));

    /// <summary>
    /// Desfaz o que a transação fez nesta despesa: a simples perde o pagamento, e a do cartão, a cobrança. A despesa do
    /// cartão já paga pela fatura falha com <see cref="ErroDespesaJaPaga"/>.
    /// </summary>
    protected abstract UnitResult<Erro> DesfazerVinculoCore(IdTransacao idTransacao);

    /// <summary>
    /// Desfaz o vínculo com a <see cref="TransacaoConciliada"/>, para a avaliação do agente ler o mês como se ele ainda
    /// estivesse aberto. Não registra o vínculo como desfeito, porque ninguém o desfez de fato. Só para uso em memória:
    /// quem chama nunca grava o resultado.
    /// </summary>
    /// <exception cref="InvalidOperationException">Quando a despesa não <see cref="FoiConciliada"/>: é bug de quem chama.</exception>
    public UnitResult<Erro> ReabrirConciliacao()
    {
        if (!FoiConciliada)
            throw new InvalidOperationException("A despesa não tem vínculo da conciliação para reabrir.");

        IdTransacao idTransacaoConciliada = TransacaoConciliada.Value;
        return DesfazerPagamentoFaturaCore().Bind(() => DesfazerVinculoCore(idTransacaoConciliada));
    }

    /// <summary>
    /// Desfaz o pagamento da fatura, que impede o vínculo de sair. Por padrão, nada: a simples não é paga pela fatura, e a
    /// parcelada nunca <see cref="FoiConciliada"/>, então não passa pela reabertura.
    /// </summary>
    protected virtual UnitResult<Erro> DesfazerPagamentoFaturaCore() => UnitResult.Success<Erro>();
}
