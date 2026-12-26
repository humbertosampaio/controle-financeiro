using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes.Eventos;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>
/// A importação do extrato de uma conta. É por ela que a importação seguinte da conta descobre se ficou um buraco entre
/// as duas.
/// </summary>
public sealed class ImportacaoExtrato : Importacao
{
    /// <summary>
    /// Quantos dias antes do fim desta importação a sincronização seguinte da conta volta a ler, quando ela não pede
    /// outro período. O pedido de um período escolhido, dentro do histórico do Open Finance, sobrepõe este padrão.
    /// </summary>
    internal const int DiasReleituraPadrao = 7;

    public IdConta IdConta { get; private set; }

    private ImportacaoExtrato()
    {
    }

    private ImportacaoExtrato(
        IdImportacao id,
        IdUsuario idUsuario,
        IdConta idConta,
        Periodo periodo,
        int lidas,
        DateTimeOffset importadaEm)
            : base(id, idUsuario, periodo, lidas, importadaEm)
    {
        IdConta = idConta;
    }

    /// <summary>Registra a importação e o <see cref="ExtratoContaImportadoEvent"/> dela.</summary>
    /// <param name="lidas">Quantos lançamentos o extrato trazia.</param>
    /// <remarks>
    /// Interno pois o <paramref name="idUsuario"/> precisa ser o dono da conta, e só a
    /// <see cref="Services.ImportacaoFactory"/>, que recebe a conta, garante isso.
    /// </remarks>
    internal static ImportacaoExtrato Registrar(
        IdUsuario idUsuario,
        IdConta idConta,
        Periodo periodo,
        int lidas,
        DateTimeOffset importadaEm)
    {
        ImportacaoExtrato importacao = new(IdImportacao.FromNewVersion7Guid(), idUsuario, idConta, periodo, lidas, importadaEm);
        importacao.RegistrarEvento(new ExtratoContaImportadoEvent(idUsuario, importacao.Id, idConta));

        return importacao;
    }

    /// <summary>
    /// Os dias entre o fim da <paramref name="ultima"/> importação da conta e o início desta, que nenhuma
    /// importação cobriu. Nada quando é a primeira importação ou quando os períodos se tocam ou se sobrepõem.
    /// </summary>
    /// <param name="ultima">A importação mais recente da mesma conta, antes desta.</param>
    /// <exception cref="ArgumentException">Quando a importação anterior é de outra conta.</exception>
    public Maybe<Periodo> PeriodoNaoImportado(Maybe<ImportacaoExtrato> ultima)
    {
        if (ultima.HasNoValue)
            return Maybe.None;

        if (ultima.Value.IdConta != IdConta)
            throw new ArgumentException("A importação anterior é de outra conta.", nameof(ultima));

        // O período entre as duas só existe quando sobra pelo menos um dia: com os períodos se tocando ou se
        // sobrepondo, o início fica depois do fim, o Criar falha, e não há período não importado.
        return Periodo
            .Criar(ultima.Value.Periodo.Fim.AddDays(1), Periodo.Inicio.AddDays(-1))
            .AsMaybe();
    }

    /// <summary>
    /// O período padrão que a sincronização seguinte da conta lê, quando ela não pede outro: de
    /// <see cref="DiasReleituraPadrao"/> dias antes do fim desta importação até <paramref name="hoje"/>, para pegar os
    /// lançamentos que a fonte só mostrou depois. Nunca começa depois de <paramref name="hoje"/>.
    /// </summary>
    public Periodo ObterPeriodoReleitura(DateOnly hoje)
    {
        DateOnly inicioReleitura = Periodo.Fim.AddDays(-DiasReleituraPadrao);

        return Periodo.Criar(inicioReleitura < hoje ? inicioReleitura : hoje, hoje).Value;
    }
}
