namespace ControleFinanceiro.WebApi.Endpoints.Importacoes.PreVisualizarExtrato;

/// <summary>
/// O que o usuário precisa resolver antes de importar o extrato. Nada dos valores nem dos lançamentos volta na
/// resposta.
/// </summary>
/// <param name="Conta">A conta de onde veio o extrato, nos formatos do cadastro da conta.</param>
/// <param name="Beneficiarios">
/// Os textos de beneficiário das saídas que ainda não são alias de nenhum beneficiário do usuário, um por forma
/// normalizada, como apareceram pela primeira vez no arquivo e na ordem dele.
/// </param>
public sealed record class PreVisualizarExtratoResponse(PreVisualizarExtratoResponse.ContaArquivo Conta, IReadOnlyList<string> Beneficiarios)
{
    /// <param name="Banco">O código COMPE do banco.</param>
    /// <param name="Tipo">O código do tipo da conta.</param>
    /// <param name="Sufixo">O final da conta: o do arquivo, ou o informado no layout que não o traz.</param>
    /// <param name="Cadastrada">Verdadeiro quando o usuário já tem a conta; falso quando precisa cadastrá-la antes de importar.</param>
    public sealed record class ContaArquivo(string Banco, int Tipo, string Sufixo, bool Cadastrada);
}
