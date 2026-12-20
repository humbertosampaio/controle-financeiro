using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261220184945_AmpliaDiaVencimentoCartao : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_cartoes_dia_vencimento",
            table: "cartoes");

        migrationBuilder.AddCheckConstraint(
            name: "CK_cartoes_dia_vencimento",
            table: "cartoes",
            sql: "dia_vencimento BETWEEN 1 AND 31");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_cartoes_dia_vencimento",
            table: "cartoes");

        migrationBuilder.AddCheckConstraint(
            name: "CK_cartoes_dia_vencimento",
            table: "cartoes",
            sql: "dia_vencimento BETWEEN 1 AND 24");
    }
}
