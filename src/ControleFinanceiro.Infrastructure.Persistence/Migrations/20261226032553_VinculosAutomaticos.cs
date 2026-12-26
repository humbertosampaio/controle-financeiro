using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261226032553_VinculosAutomaticos : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "vinculos_automaticos",
            columns: table => new
            {
                id_transacao = table.Column<Guid>(type: "uuid", nullable: false),
                id_despesa = table.Column<Guid>(type: "uuid", nullable: false),
                confianca = table.Column<int>(type: "integer", nullable: false),
                criterios = table.Column<int[]>(type: "integer[]", nullable: false),
                registrado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_vinculos_automaticos", x => new { x.id_despesa, x.id_transacao });
                table.ForeignKey(
                    name: "FK_vinculos_automaticos_despesas_id_despesa",
                    column: x => x.id_despesa,
                    principalTable: "despesas",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_vinculos_automaticos_transacoes_id_transacao",
                    column: x => x.id_transacao,
                    principalTable: "transacoes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_vinculos_automaticos_id_transacao",
            table: "vinculos_automaticos",
            column: "id_transacao");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "vinculos_automaticos");
    }
}
