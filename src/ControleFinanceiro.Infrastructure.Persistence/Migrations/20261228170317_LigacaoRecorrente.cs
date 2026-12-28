using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261228170317_LigacaoRecorrente : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "ligacao_recorrente",
            table: "despesas",
            type: "integer",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_despesas_ligacao_recorrente",
            table: "despesas",
            sql: "ligacao_recorrente IS NULL OR (ligacao_recorrente = 0) = (id_despesa_recorrente IS NOT NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "CK_despesas_ligacao_recorrente_so_adiada",
            table: "despesas",
            sql: "ligacao_recorrente IS NULL OR tipo = 'adiada'");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_despesas_ligacao_recorrente",
            table: "despesas");

        migrationBuilder.DropCheckConstraint(
            name: "CK_despesas_ligacao_recorrente_so_adiada",
            table: "despesas");

        migrationBuilder.DropColumn(
            name: "ligacao_recorrente",
            table: "despesas");
    }
}
