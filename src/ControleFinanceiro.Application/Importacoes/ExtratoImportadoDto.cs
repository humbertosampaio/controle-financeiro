using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.Importacoes;

/// <summary>
/// O relato da importação de um extrato, para quem a pediu montar a própria resposta. Nada do conteúdo dos lançamentos
/// entra nele.
/// </summary>
/// <param name="ContaCriada">Se a conta não existia e foi criada pela importação, com o apelido padrão.</param>
/// <param name="BeneficiariosSemAlias">
/// Quantos textos de beneficiário distintos do extrato ainda não são alias, inclusive o da saída em transferência própria
/// e o do aporte numa empresa do usuário, que a fila de pendências deixa de fora.
/// </param>
/// <param name="PeriodoNaoImportado">Os dias entre a importação anterior da conta e esta que nenhuma importação cobriu.</param>
/// <param name="SomaPeriodo">Falha, com o aviso em texto, quando a soma das transações gravadas no período não fecha com a do extrato.</param>
public sealed record ExtratoImportadoDto(
    IdImportacao IdImportacao,
    IdConta IdConta,
    Banco Banco,
    SufixoConta SufixoConta,
    bool ContaCriada,
    Periodo Periodo,
    int Lidas,
    int Novas,
    int JaExistentes,
    int BeneficiariosSemAlias,
    Maybe<Periodo> PeriodoNaoImportado,
    Result SomaPeriodo);
