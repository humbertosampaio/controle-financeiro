using ControleFinanceiro.Domain.Cartoes.Eventos;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Cartoes;

[ValueObject]
public readonly partial struct IdCartao
{
    private static Validation Validate(Guid input) => Id.Validar(input);
}

public sealed class Cartao : AggregateRoot<IdCartao>, IPertenceAoUsuario
{
    /// <summary>
    /// Quantos dias corridos depois do dia de vencimento o banco pode empurrar o vencimento que cai em fim de semana ou
    /// feriado: cobre o fim de semana emendado num feriado.
    /// </summary>
    public const int ToleranciaDiasVencimento = 4;

    public IdUsuario IdUsuario { get; private set; }
    public Banco Banco { get; private set; } = null!;
    public SufixoCartao Sufixo { get; private set; } = null!;
    public CicloFatura CicloFatura { get; private set; } = null!;
    public OrigemCicloFatura OrigemCicloFatura { get; private set; } = null!;
    public PapelCartao Papel { get; private set; } = null!;
    public OrigemPapelCartao OrigemPapel { get; private set; } = null!;

    /// <summary>O cartão é o principal vigente do banco, o dono do pagamento da fatura.</summary>
    public bool EhPrincipal => Papel == PapelCartao.Principal;

    /// <summary>
    /// O ciclo da fatura veio do padrão ou da fonte, e o usuário ainda não o confirmou: os dias podem estar errados até ele
    /// os corrigir.
    /// </summary>
    public bool CicloFaturaAguardaConfirmacao => OrigemCicloFatura != OrigemCicloFatura.Usuario;

    private Cartao()
    {
    }

    private Cartao(
        IdCartao id,
        IdUsuario idUsuario,
        Banco banco,
        SufixoCartao sufixo,
        CicloFatura cicloFatura,
        OrigemCicloFatura origemCicloFatura,
        PapelCartao papel,
        OrigemPapelCartao origemPapel)
        : base(id)
    {
        IdUsuario = idUsuario;
        Banco = banco;
        Sufixo = sufixo;
        CicloFatura = cicloFatura;
        OrigemCicloFatura = origemCicloFatura;
        Papel = papel;
        OrigemPapel = origemPapel;
    }

    /// <remarks>
    /// Interno pois o usuário não pode ter dois cartões do mesmo banco com o mesmo final, nem dois principais no mesmo
    /// banco, e só a <see cref="CartoesUsuario"/>, que reúne os cartões do usuário, confere isso.
    /// </remarks>
    internal static Cartao Criar(
        IdUsuario idUsuario,
        Banco banco,
        SufixoCartao sufixo,
        CicloFatura cicloFatura,
        OrigemCicloFatura origemCicloFatura,
        PapelCartao papel,
        OrigemPapelCartao origemPapel)
    {
        return new Cartao(
            IdCartao.FromNewVersion7Guid(),
            idUsuario,
            banco,
            sufixo,
            cicloFatura,
            origemCicloFatura,
            papel,
            origemPapel);
    }

    /// <summary>A correção do ciclo pelo usuário, que passa a ser a origem dele.</summary>
    /// <remarks>
    /// <para>
    /// Interno pois os finais da mesma fatura têm o mesmo ciclo (<see cref="EhDaMesmaFaturaQue"/>), e só a
    /// <see cref="CartoesUsuario"/>, que reúne os cartões do usuário, garante isso.
    /// </para>
    /// <para>
    /// Quando os dias mudam, registra o <see cref="CicloFaturaCartaoAlteradoEvent"/>: as despesas do cartão que nenhuma
    /// fatura importada trouxe passam a seguir o ciclo novo. Com o mesmo ciclo, só a origem muda.
    /// </para>
    /// </remarks>
    internal void AlterarCicloFatura(CicloFatura cicloFatura)
    {
        if (CicloFatura != cicloFatura)
            RegistrarEvento(new CicloFaturaCartaoAlteradoEvent(IdUsuario, Id));

        CicloFatura = cicloFatura;
        OrigemCicloFatura = OrigemCicloFatura.Usuario;
    }

    /// <remarks>
    /// Interno pois o banco tem um só principal vigente, e só a <see cref="CartoesUsuario"/>, que reúne os
    /// cartões do usuário, confere isso.
    /// </remarks>
    internal void AlterarPapel(PapelCartao papel, OrigemPapelCartao origemPapel)
    {
        Papel = papel;
        OrigemPapel = origemPapel;
    }

    public bool PossuiBancoESufixo(Banco banco, SufixoCartao sufixo) => Banco == banco && Sufixo == sufixo;

    /// <summary>
    /// Verdadeiro quando os dois cartões saem na mesma fatura: mesmo banco e mesmo ciclo da fatura. No C6, cada final é um
    /// cartão, e os finais da mesma fatura são pagos juntos. Um cartão é da mesma fatura que ele mesmo.
    /// </summary>
    public bool EhDaMesmaFaturaQue(Cartao outro) =>
        Banco == outro.Banco && CicloFatura == outro.CicloFatura;

    /// <summary>
    /// Confere o vencimento da fatura com o ciclo cadastrado: ele cai do dia de vencimento do cartão, no mês dele, até
    /// <see cref="ToleranciaDiasVencimento"/> dias corridos depois, como o banco faz com o vencimento que cai em fim de
    /// semana ou feriado. Falha com um aviso de texto fixo, sem dado do usuário, que não impede a importação.
    /// </summary>
    public Result ConferirVencimento(VencimentoFatura vencimento)
    {
        DateOnly cadastrado = ObterVencimentoNoMes(vencimento.Mes);

        return Result.SuccessIf(
            vencimento >= cadastrado && vencimento <= cadastrado.AddDays(ToleranciaDiasVencimento),
            "O vencimento da fatura não fecha com o dia de vencimento cadastrado no cartão: confira a data do vencimento e o ciclo do cartão.");
    }

    /// <summary>O vencimento da fatura do cartão no mês, no dia de vencimento dele.</summary>
    public VencimentoFatura ObterVencimentoNoMes(MesReferencia mesVencimento) => CicloFatura.ObterVencimentoNoMes(mesVencimento);

    /// <inheritdoc cref="Cartoes.CicloFatura.DataOcorrenciaQueVenceEm"/>
    public DateOnly DataOcorrenciaQueVenceEm(MesReferencia mesVencimento, DiaValidoEmTodoMes dia) =>
        CicloFatura.DataOcorrenciaQueVenceEm(mesVencimento, dia);
}
