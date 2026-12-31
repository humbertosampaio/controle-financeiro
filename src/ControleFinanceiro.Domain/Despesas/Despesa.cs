using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using System.Buffers.Binary;
using System.Security.Cryptography;

namespace ControleFinanceiro.Domain.Despesas;

[ValueObject]
public readonly partial struct IdDespesa
{
    private const int TamanhoGuid = 16;

    /// <summary>Os quatro bits altos do byte 6 do Guid, que guardam a versão.</summary>
    private const byte MascaraVersao = 0xF0;

    /// <summary>Os dois bits altos do byte 8 do Guid, que guardam a variante.</summary>
    private const byte MascaraVariante = 0xC0;

    private static Validation Validate(Guid input) => Id.Validar(input);

    /// <summary>
    /// O id da despesa que nasce da recorrente no mês, sempre o mesmo para o mesmo par: a despesa prevista é calculada a cada
    /// consulta e precisa continuar sendo a mesma. A compra ligada depois à recorrente mantém o id com que nasceu.
    /// </summary>
    /// <remarks>
    /// Um Guid v7 com o tempo do primeiro dia do mês, à meia-noite UTC, e a parte aleatória tirada do SHA-256 da recorrente, do
    /// ano e do mês. Mudar o cálculo muda o id de despesas já gravadas.
    /// </remarks>
    /// <param name="mesReferencia">O mês do pagamento, de 01/1970 em diante.</param>
    /// <exception cref="ArgumentOutOfRangeException">Quando o mês é anterior a 01/1970, que o Guid v7 não representa.</exception>
    public static IdDespesa DaRecorrente(IdDespesaRecorrente idDespesaRecorrente, MesReferencia mesReferencia)
    {
        Span<byte> origem = stackalloc byte[TamanhoGuid + sizeof(int) + sizeof(int)];
        idDespesaRecorrente.Value.TryWriteBytes(origem, bigEndian: true, out _);
        BinaryPrimitives.WriteInt32BigEndian(origem[TamanhoGuid..], mesReferencia.Ano);
        BinaryPrimitives.WriteInt32BigEndian(origem[(TamanhoGuid + sizeof(int))..], mesReferencia.Mes);

        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(origem, hash);

        // O CreateVersion7 dá o tempo, a versão e a variante; o hash entra nos outros bits, sem tocar nesses.
        DateTimeOffset inicioMes = new(mesReferencia.Inicio, TimeOnly.MinValue, TimeSpan.Zero);
        Span<byte> id = stackalloc byte[TamanhoGuid];
        Guid.CreateVersion7(inicioMes).TryWriteBytes(id, bigEndian: true, out _);
        id[6] = (byte)((id[6] & MascaraVersao) | (hash[0] & ~MascaraVersao));
        id[7] = hash[1];
        id[8] = (byte)((id[8] & MascaraVariante) | (hash[2] & ~MascaraVariante));
        hash[3..10].CopyTo(id[9..]);

        return From(new Guid(id, bigEndian: true));
    }
}

public abstract class Despesa : AggregateRoot<IdDespesa>, IPertenceAoUsuario
{
    private readonly List<VinculoDesfeito> _vinculosDesfeitos = [];
    private readonly List<VinculoAutomatico> _vinculosAutomaticos = [];

    public IdUsuario IdUsuario { get; protected set; }
    public IdBeneficiario IdBeneficiario { get; protected set; }
    public TextoObrigatorio Descricao { get; protected set; } = null!;
    public IdCategoriaDespesa? IdCategoria { get; protected set; }
    public DateOnly DataOcorrencia { get; protected set; }
    public FormaPagamento FormaPagamento { get; protected set; } = null!;

    /// <summary>A recorrente de que a despesa nasceu ou a que ela foi ligada depois, ou nulo quando ela não é de nenhuma.</summary>
    public IdDespesaRecorrente? IdDespesaRecorrente { get; protected set; }

    /// <summary>As transações cujo vínculo com esta despesa foi desfeito e não foi refeito à mão.</summary>
    public IReadOnlyList<VinculoDesfeito> VinculosDesfeitos => _vinculosDesfeitos.AsReadOnly();

    /// <summary>
    /// Os vínculos que o agente fez com esta despesa sem perguntar. O desfeito continua aqui, para o erro do agente poder
    /// ser medido; o refeito à mão sai, porque a decisão passou a ser do usuário.
    /// </summary>
    public IReadOnlyList<VinculoAutomatico> VinculosAutomaticos => _vinculosAutomaticos.AsReadOnly();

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

    /// <summary>
    /// Troca a categoria só desta despesa. Falha com <see cref="ErroCategoriaDefinidaRecorrente"/> quando ela é de uma
    /// recorrente.
    /// </summary>
    /// <remarks>Interno porque só o <see cref="Services.AlteracaoCategoriaDespesaService"/> confere de quem é a categoria.</remarks>
    internal UnitResult<Erro> AlterarCategoria(IdCategoriaDespesa idCategoria)
    {
        if (IdDespesaRecorrente is not null)
            return ErroCategoriaDefinidaRecorrente.Instancia;

        IdCategoria = idCategoria;
        return UnitResult.Success<Erro>();
    }

    /// <summary>O pagamento que cai no mês de referência, ou nada quando a despesa não tem pagamento nele.</summary>
    public abstract Maybe<Pagamento> PagamentoDoMes(MesReferencia mesReferencia);

    /// <summary>
    /// O valor que vale para o pagamento do mês: o efetivo quando pago, o cobrado quando a fatura o cobrou, senão o
    /// projetado. Nada quando a despesa não tem pagamento no mês.
    /// </summary>
    public abstract Maybe<ReaisNaoNegativo> ValorVigenteDoMes(MesReferencia mesReferencia);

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
    /// Verdadeiro quando o pagamento do mês está pendente e nenhuma compra do cartão o cobrou: falta a transação dela
    /// no extrato. A despesa cobrada e pendente só da fatura já tem a dela.
    /// </summary>
    public bool AguardaVinculo(MesReferencia mesReferencia)
    {
        return PagamentoDoMes(mesReferencia).Map(p => p.EstaPendente).GetValueOrDefault(defaultValue: false)
            && !FoiCobradaEm(mesReferencia);
    }

    /// <summary>Verdadeiro quando uma compra do cartão cobrou o pagamento que cai no mês.</summary>
    protected abstract bool FoiCobradaEm(MesReferencia mesReferencia);

    /// <summary>
    /// Verdadeiro quando a despesa passa pela conciliação da despesa prevista: a que nasce da recorrente fica pendente, à
    /// espera do vínculo com a transação do extrato, que o agente sugere. A lançada avulsa também pode ganhar vínculo (a
    /// adiada cobrada depois por uma compra), mas fica fora, assim como as parcelas, que a conciliação automática vincula.
    /// </summary>
    public virtual bool PassaPelaConciliacao => IdDespesaRecorrente is not null;

    /// <summary>
    /// A transação do vínculo confirmado, o que o usuário fez com a despesa prevista pela recorrente: a saída que pagou a
    /// simples ou a compra que cobrou a adiada. Nada quando a despesa não <see cref="PassaPelaConciliacao"/>, ainda não
    /// tem vínculo ou o vínculo é automático: a avaliação lê daqui o gabarito, e o agente não pode ser medido contra as
    /// próprias decisões.
    /// </summary>
    public Maybe<IdTransacao> TransacaoVinculoConfirmado =>
        PassaPelaConciliacao ? TransacaoVinculada.Where(id => !VinculoEhAutomatico(id)) : Maybe<IdTransacao>.None;

    /// <summary>
    /// Verdadeiro quando o usuário já vinculou a despesa prevista a uma transação, a <see cref="TransacaoVinculoConfirmado"/>.
    /// </summary>
    public bool TemVinculoConfirmado => TransacaoVinculoConfirmado.HasValue;

    /// <summary>
    /// A transação vinculada à despesa inteira, viesse ela ou não de uma recorrente. A parcelada, vinculada parcela a
    /// parcela, não tem uma só.
    /// </summary>
    protected abstract Maybe<IdTransacao> TransacaoVinculada { get; }

    /// <summary>Verdadeiro quando a transação é a <see cref="TransacaoVinculoConfirmado"/> da despesa.</summary>
    public bool VinculoFoiConfirmado(IdTransacao idTransacao) => TransacaoVinculoConfirmado == idTransacao;

    /// <summary>
    /// Verdadeiro quando a despesa usa a transação por outro caminho que não o vínculo do usuário com a despesa prevista:
    /// o pagamento da fatura, a cobrança de uma parcela, o vínculo da despesa lançada avulsa ou o vínculo automático.
    /// </summary>
    public bool UsaTransacaoSemVinculoConfirmado(IdTransacao idTransacao) =>
        UsaTransacao(idTransacao) && !VinculoFoiConfirmado(idTransacao);

    /// <summary>Verdadeiro quando a despesa tem um pagamento que cai no mês de referência.</summary>
    public bool TemPagamentoNoMes(MesReferencia mesReferencia) => PagamentoDoMes(mesReferencia).HasValue;

    /// <summary>
    /// O <see cref="AguardaVinculo"/> do mês como se o usuário não tivesse vinculado a despesa prevista: verdadeiro
    /// também quando a despesa <see cref="TemPagamentoNoMes"/> e <see cref="TemVinculoConfirmado"/>.
    /// </summary>
    public bool AguardaVinculoReaberto(MesReferencia mesReferencia) =>
        AguardaVinculo(mesReferencia) || (TemPagamentoNoMes(mesReferencia) && TemVinculoConfirmado);

    /// <summary>Verdadeiro quando o vínculo da transação com esta despesa foi desfeito, e só um vínculo manual o refaz.</summary>
    public bool VinculoFoiDesfeito(IdTransacao idTransacao) => _vinculosDesfeitos.Contains((VinculoDesfeito)idTransacao);

    /// <summary>Verdadeiro quando o vínculo vigente da transação com esta despesa foi feito pelo agente, sem perguntar.</summary>
    public bool VinculoEhAutomatico(IdTransacao idTransacao) =>
        _vinculosAutomaticos.Exists(v => v.IdTransacao == idTransacao) && UsaTransacao(idTransacao);

    /// <summary>
    /// O registro do vínculo automático com a transação que pagou ou cobrou o pagamento do mês, ou nada quando não foi o
    /// agente que a vinculou, ou quando não há vínculo.
    /// </summary>
    public Maybe<VinculoAutomatico> VinculoAutomaticoDoMes(MesReferencia mesReferencia) =>
        _vinculosAutomaticos.TryFirst(v => UsaTransacaoNoMes(v.IdTransacao, mesReferencia));

    /// <summary>Verdadeiro quando a transação pagou ou cobrou o pagamento desta despesa que cai no mês.</summary>
    private bool UsaTransacaoNoMes(IdTransacao idTransacao, MesReferencia mesReferencia)
    {
        return PagamentosRealizadosPor(idTransacao).Any(p => p.MesReferencia == mesReferencia)
            || PagamentoCobradoPor(idTransacao).Where(p => p.MesReferencia == mesReferencia).HasValue;
    }

    /// <summary>
    /// Registra que o agente fez o vínculo sem perguntar. Interno porque só vale logo depois do vínculo feito, e quem o faz é
    /// um serviço de domínio.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Quando a despesa não usa a transação ou já tem o registro dela: é bug de quem chama.
    /// </exception>
    internal void RegistrarVinculoAutomatico(VinculoAutomatico vinculoAutomatico)
    {
        if (!UsaTransacao(vinculoAutomatico.IdTransacao))
            throw new InvalidOperationException("A despesa não usa a transação do vínculo automático.");

        if (VinculoEhAutomatico(vinculoAutomatico.IdTransacao))
            throw new InvalidOperationException("O vínculo automático com a transação já está registrado.");

        _vinculosAutomaticos.Add(vinculoAutomatico);
    }

    /// <summary>
    /// Vincula a transação à despesa. O vínculo já desfeito falha com <see cref="ErroVinculoDesfeito"/>, a não ser que quem
    /// chama o refaça: aí ele deixa de constar como desfeito. O registro de um vínculo automático anterior do par sai. Na
    /// falha, nada muda.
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
            .Tap(() => _vinculosAutomaticos.RemoveAll(v => v.IdTransacao == idTransacao))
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
    /// Desfaz o vínculo com a <see cref="TransacaoVinculoConfirmado"/>, para a avaliação do agente ler o mês como se ele
    /// ainda estivesse aberto. Não registra o vínculo como desfeito, porque ninguém o desfez de fato. Só para uso em
    /// memória: quem chama nunca grava o resultado.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Quando a despesa não <see cref="TemVinculoConfirmado"/>: é bug de quem chama.
    /// </exception>
    public UnitResult<Erro> ReabrirVinculo()
    {
        if (!TemVinculoConfirmado)
            throw new InvalidOperationException("A despesa não tem vínculo confirmado para reabrir.");

        IdTransacao idTransacaoVinculada = TransacaoVinculoConfirmado.Value;
        return DesfazerPagamentoFaturaCore().Bind(() => DesfazerVinculoCore(idTransacaoVinculada));
    }

    /// <summary>
    /// Desfaz o pagamento da fatura, que impede o vínculo de sair. Por padrão, nada: a simples não é paga pela fatura, e a
    /// parcelada nunca <see cref="TemVinculoConfirmado"/>, então não passa pela reabertura.
    /// </summary>
    protected virtual UnitResult<Erro> DesfazerPagamentoFaturaCore() => UnitResult.Success<Erro>();
}
