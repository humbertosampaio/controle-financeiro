using ControleFinanceiro.Domain.Importacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.Importacoes;

/// <summary>
/// Porta de leitura de um arquivo de extrato de conta. Cada layout é um adaptador, escolhido pela
/// <see cref="Fonte"/> que o usuário informa ao importar.
/// </summary>
public interface ILeitorExtrato
{
    FonteImportacao Fonte { get; }

    /// <summary>
    /// Lê o arquivo inteiro. Falha quando ele não está no layout da <see cref="Fonte"/> ou quando os saldos
    /// não fecham com os lançamentos (<see cref="ExtratoArquivo.Criar"/>); a mensagem cita no máximo o número da
    /// linha ou as datas, e nunca o conteúdo do arquivo.
    /// </summary>
    Task<Result<ExtratoArquivo, FalhaLeituraArquivo>> LerAsync(Stream arquivo, CancellationToken cancellationToken);
}
