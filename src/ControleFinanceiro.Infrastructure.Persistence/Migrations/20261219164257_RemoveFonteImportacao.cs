using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261219164257_RemoveFonteImportacao : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "fonte",
            table: "importacoes");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "fonte",
            table: "importacoes",
            type: "text",
            nullable: false,
            defaultValue: "");

        // A fonte de arquivo não volta: a coluna recriada recebe a fonte do Open Finance do tipo da importação.
        migrationBuilder.Sql("UPDATE importacoes SET fonte = CASE WHEN tipo = 'extrato' THEN 'open-finance-conta' ELSE 'open-finance-cartao' END;");
    }
}
