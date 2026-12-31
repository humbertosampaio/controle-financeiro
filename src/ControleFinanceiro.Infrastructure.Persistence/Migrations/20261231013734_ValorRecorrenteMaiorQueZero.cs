using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261231013734_ValorRecorrenteMaiorQueZero : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_despesas_recorrentes_valor",
            table: "despesas_recorrentes");

        migrationBuilder.AddCheckConstraint(
            name: "CK_despesas_recorrentes_valor",
            table: "despesas_recorrentes",
            sql: "valor > 0");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_despesas_recorrentes_valor",
            table: "despesas_recorrentes");

        migrationBuilder.AddCheckConstraint(
            name: "CK_despesas_recorrentes_valor",
            table: "despesas_recorrentes",
            sql: "valor >= 0");
    }
}
