using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20270101173330_RenomeiaCheckTransferenciasProprias : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_transferencias_proprias_pontas",
            table: "transferencias_proprias");

        migrationBuilder.AddCheckConstraint(
            name: "CK_transferencias_proprias_saida_entrada",
            table: "transferencias_proprias",
            sql: "id_transacao_saida <> id_transacao_entrada");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_transferencias_proprias_saida_entrada",
            table: "transferencias_proprias");

        migrationBuilder.AddCheckConstraint(
            name: "CK_transferencias_proprias_pontas",
            table: "transferencias_proprias",
            sql: "id_transacao_saida <> id_transacao_entrada");
    }
}
