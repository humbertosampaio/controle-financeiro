using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223014609_VinculosDesfeitos : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "vinculos_desfeitos",
            columns: table => new
            {
                id_transacao = table.Column<Guid>(type: "uuid", nullable: false),
                id_despesa = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_vinculos_desfeitos", x => new { x.id_despesa, x.id_transacao });
                table.ForeignKey(
                    name: "FK_vinculos_desfeitos_despesas_id_despesa",
                    column: x => x.id_despesa,
                    principalTable: "despesas",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_vinculos_desfeitos_transacoes_id_transacao",
                    column: x => x.id_transacao,
                    principalTable: "transacoes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_vinculos_desfeitos_id_transacao",
            table: "vinculos_desfeitos",
            column: "id_transacao");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "vinculos_desfeitos");
    }
}
