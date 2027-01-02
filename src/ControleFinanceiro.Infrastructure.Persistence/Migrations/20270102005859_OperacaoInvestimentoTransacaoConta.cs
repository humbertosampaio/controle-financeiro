using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20270102005859_OperacaoInvestimentoTransacaoConta : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "operacao_investimento",
            table: "transacoes",
            type: "integer",
            nullable: true);

        // 0 é NaoInformada: o CHECK exige a coluna preenchida também nas linhas da conta já gravadas.
        migrationBuilder.Sql("UPDATE transacoes SET operacao_investimento = 0 WHERE tipo = 'conta';");

        migrationBuilder.AddCheckConstraint(
            name: "CK_transacoes_operacao_investimento",
            table: "transacoes",
            sql: "(tipo = 'conta') = (operacao_investimento IS NOT NULL)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_transacoes_operacao_investimento",
            table: "transacoes");

        migrationBuilder.DropColumn(
            name: "operacao_investimento",
            table: "transacoes");
    }
}
