using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261218000452_RenomeiaLayoutImportacaoParaFonte : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(
            name: "layout",
            table: "importacoes",
            newName: "fonte");

        migrationBuilder.AlterColumn<string>(
            name: "tipo",
            table: "importacoes",
            type: "character varying(13)",
            maxLength: 13,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(21)",
            oldMaxLength: 21);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(
            name: "fonte",
            table: "importacoes",
            newName: "layout");

        migrationBuilder.AlterColumn<string>(
            name: "tipo",
            table: "importacoes",
            type: "character varying(21)",
            maxLength: 21,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(13)",
            oldMaxLength: 13);
    }
}
