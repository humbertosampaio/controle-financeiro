using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261228170023_MargemValorRecorrente : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // As recorrentes que já existem recebem 20. O valor padrão sai em seguida: quem cadastra sempre manda a margem.
        migrationBuilder.AddColumn<decimal>(
            name: "margem_valor",
            table: "despesas_recorrentes",
            type: "numeric(5,2)",
            precision: 5,
            scale: 2,
            nullable: false,
            defaultValue: 20m);

        migrationBuilder.AlterColumn<decimal>(
            name: "margem_valor",
            table: "despesas_recorrentes",
            type: "numeric(5,2)",
            precision: 5,
            scale: 2,
            nullable: false,
            oldClrType: typeof(decimal),
            oldType: "numeric(5,2)",
            oldPrecision: 5,
            oldScale: 2,
            oldDefaultValue: 20m);

        migrationBuilder.AddCheckConstraint(
            name: "CK_despesas_recorrentes_margem_valor",
            table: "despesas_recorrentes",
            sql: "margem_valor BETWEEN 0 AND 100");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_despesas_recorrentes_margem_valor",
            table: "despesas_recorrentes");

        migrationBuilder.DropColumn(
            name: "margem_valor",
            table: "despesas_recorrentes");
    }
}
