using ControleFinanceiro.Domain.Importacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.Importacoes;

/// <summary>
/// Porta de leitura de um arquivo de fatura de cartão. Cada layout é um adaptador, escolhido pela
/// <see cref="Fonte"/> que o usuário informa ao importar.
/// </summary>
public interface ILeitorFatura
{
    FonteImportacao Fonte { get; }

    /// <summary>
    /// Lê o arquivo inteiro. Falha quando ele não está no layout da <see cref="Fonte"/> ou quando não traz
    /// lançamentos (<see cref="Fatura.Criar"/>); a mensagem cita no máximo o número da linha, e nunca o conteúdo do
    /// arquivo.
    /// </summary>
    Task<Result<Fatura, FalhaLeituraArquivo>> LerAsync(Stream arquivo, CancellationToken cancellationToken);
}
