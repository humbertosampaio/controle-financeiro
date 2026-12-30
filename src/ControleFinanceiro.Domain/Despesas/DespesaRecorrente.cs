using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas.Eventos;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Despesas;

[ValueObject]
public readonly partial struct IdDespesaRecorrente
{
    private static Validation Validate(Guid input) => Id.Validar(input);
}

public sealed class DespesaRecorrente : AggregateRoot<IdDespesaRecorrente>, IPertenceAoUsuario
{
    public IdUsuario IdUsuario { get; private set; }
    public IdBeneficiario IdBeneficiario { get; private set; }
    public TextoObrigatorio Descricao { get; private set; } = null!;
    public IdCategoriaDespesa IdCategoria { get; private set; }
    public FormaPagamento FormaPagamento { get; private set; } = null!;
    public IdCartao? IdCartao { get; private set; }
    public ReaisNaoNegativo Valor { get; private set; } = null!;
    public MargemValor MargemValor { get; private set; } = null!;
    public DiaOcorrenciaRecorrente DiaOcorrencia { get; private set; } = null!;
    public MesInicioRecorrente MesInicio { get; private set; } = null!;

    private DespesaRecorrente()
    {
    }

    private DespesaRecorrente(
        IdDespesaRecorrente id,
        IdUsuario idUsuario,
        IdBeneficiario idBeneficiario,
        TextoObrigatorio descricao,
        IdCategoriaDespesa idCategoria,
        FormaPagamento formaPagamento,
        IdCartao? idCartao,
        ReaisNaoNegativo valor,
        MargemValor margemValor,
        DiaOcorrenciaRecorrente diaOcorrencia,
        MesInicioRecorrente mesInicio)
            : base(id)
    {
        IdUsuario = idUsuario;
        IdBeneficiario = idBeneficiario;
        Descricao = descricao;
        IdCategoria = idCategoria;
        FormaPagamento = formaPagamento;
        IdCartao = idCartao;
        Valor = valor;
        MargemValor = margemValor;
        DiaOcorrencia = diaOcorrencia;
        MesInicio = mesInicio;
    }

    /// <remarks>
    /// Interno pois o cartão, o beneficiário e a categoria precisam ser do usuário, e a mesma despesa não pode ser
    /// cadastrada duas vezes; só a <see cref="Services.DespesaRecorrenteFactory"/>, que recebe as instâncias e as
    /// recorrentes do usuário, confere isso. Ela também garante o cartão no crédito, e só nele.
    /// </remarks>
    internal static DespesaRecorrente Criar(
        IdUsuario idUsuario,
        IdBeneficiario idBeneficiario,
        TextoObrigatorio descricao,
        IdCategoriaDespesa idCategoria,
        FormaPagamento formaPagamento,
        IdCartao? idCartao,
        ReaisNaoNegativo valor,
        MargemValor margemValor,
        DiaOcorrenciaRecorrente diaOcorrencia,
        MesInicioRecorrente mesInicio)
    {
        DespesaRecorrente despesaRecorrente = new(
            IdDespesaRecorrente.FromNewVersion7Guid(),
            idUsuario,
            idBeneficiario,
            descricao,
            idCategoria,
            formaPagamento,
            idCartao,
            valor,
            margemValor,
            diaOcorrencia,
            mesInicio);

        despesaRecorrente.RegistrarEvento(new DespesaRecorrenteCadastradaEvent(idUsuario, despesaRecorrente.Id));
        return despesaRecorrente;
    }

    /// <summary>Se é do mesmo beneficiário, com a mesma descrição sem contar caixa, acentos e espaços repetidos.</summary>
    public bool PossuiBeneficiarioEDescricao(IdBeneficiario idBeneficiario, TextoObrigatorio descricao) =>
        IdBeneficiario == idBeneficiario && (TextoNormalizado)Descricao == (TextoNormalizado)descricao;

    /// <remarks>
    /// O valor novo vale para toda despesa ainda só prevista, de qualquer mês, e a gravada mantém o dela. Registra o
    /// <see cref="ValorRecorrenteAlteradoEvent"/> só quando o valor muda.
    /// </remarks>
    public void AlterarValor(ReaisNaoNegativo valor)
    {
        if (Valor == valor)
            return;

        Valor = valor;
        RegistrarEvento(new ValorRecorrenteAlteradoEvent(IdUsuario, Id));
    }

    /// <remarks>Registra o <see cref="MargemRecorrenteAlteradaEvent"/> só quando a margem muda.</remarks>
    public void AlterarMargemValor(MargemValor margemValor)
    {
        if (MargemValor == margemValor)
            return;

        MargemValor = margemValor;
        RegistrarEvento(new MargemRecorrenteAlteradaEvent(IdUsuario, Id));
    }

    /// <remarks>
    /// Interno pois nenhuma despesa gravada da recorrente pode ficar antes do início; só o
    /// <see cref="Services.AlteracaoInicioRecorrenteService"/>, que recebe as despesas dela, confere isso.
    /// Registra o <see cref="InicioRecorrenteAlteradoEvent"/>.
    /// </remarks>
    internal void AlterarMesInicio(MesInicioRecorrente mesInicio)
    {
        MesInicio = mesInicio;
        RegistrarEvento(new InicioRecorrenteAlteradoEvent(IdUsuario, Id));
    }

    /// <remarks>
    /// Interno pois a categoria precisa ser do usuário; só o <see cref="Services.AlteracaoCategoriaRecorrenteService"/>, que
    /// recebe a instância, confere isso. Registra o <see cref="CategoriaRecorrenteAlteradaEvent"/>, para as despesas já gravadas
    /// receberem a categoria, mesmo que ela seja a atual: informá-la de novo repara a despesa que ficou com outra.
    /// </remarks>
    internal void AlterarCategoria(IdCategoriaDespesa idCategoria)
    {
        IdCategoria = idCategoria;
        RegistrarEvento(new CategoriaRecorrenteAlteradaEvent(IdUsuario, Id));
    }

    /// <summary>Se a recorrente já vale no mês de referência.</summary>
    public bool EstaVigenteEm(MesReferencia mesReferencia) => MesInicio.Alcanca(mesReferencia);

    /// <summary>
    /// Confere que a recorrente já vale no mês da compra. Falha com <see cref="ErroCompraAnteriorInicioRecorrente"/> quando a
    /// compra é anterior ao início.
    /// </summary>
    internal UnitResult<Erro> ConferirVigenciaEm(MesReferencia mesCompra)
    {
        return EstaVigenteEm(mesCompra)
            ? UnitResult.Success<Erro>()
            : new ErroCompraAnteriorInicioRecorrente(MesInicio);
    }

    /// <summary>Se o valor de uma compra está dentro da margem em torno do valor da recorrente.</summary>
    public bool ValorEstaProximoDe(ReaisNaoNegativo valorCompra) => MargemValor.Aceita(referencia: Valor, valorCompra);
}
