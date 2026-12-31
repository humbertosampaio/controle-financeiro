using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261231182959_TitularidadeContraparte : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "contraparte_ispb",
            table: "transacoes",
            type: "character(8)",
            fixedLength: true,
            maxLength: 8,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "contraparte_titularidade",
            table: "transacoes",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddCheckConstraint(
            name: "CK_transacoes_contraparte_ispb",
            table: "transacoes",
            sql: "contraparte_ispb IS NULL OR (contraparte_titularidade = 1 AND contraparte_ispb ~ '^[0-9]{8}$')");

        migrationBuilder.AddCheckConstraint(
            name: "CK_transacoes_contraparte_titularidade",
            table: "transacoes",
            sql: "tipo = 'conta' OR contraparte_titularidade = 0");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_transacoes_contraparte_ispb",
            table: "transacoes");

        migrationBuilder.DropCheckConstraint(
            name: "CK_transacoes_contraparte_titularidade",
            table: "transacoes");

        migrationBuilder.DropColumn(
            name: "contraparte_ispb",
            table: "transacoes");

        migrationBuilder.DropColumn(
            name: "contraparte_titularidade",
            table: "transacoes");
    }
}
