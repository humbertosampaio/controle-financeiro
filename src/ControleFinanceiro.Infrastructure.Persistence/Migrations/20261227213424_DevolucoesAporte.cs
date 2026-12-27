using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261227213424_DevolucoesAporte : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "devolucoes_aporte",
            columns: table => new
            {
                id_transacao = table.Column<Guid>(type: "uuid", nullable: false),
                id_empresa = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_devolucoes_aporte", x => new { x.id_empresa, x.id_transacao });
                table.ForeignKey(
                    name: "FK_devolucoes_aporte_empresas_id_empresa",
                    column: x => x.id_empresa,
                    principalTable: "empresas",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_devolucoes_aporte_transacoes_id_transacao",
                    column: x => x.id_transacao,
                    principalTable: "transacoes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_devolucoes_aporte_id_transacao",
            table: "devolucoes_aporte",
            column: "id_transacao");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "devolucoes_aporte");
    }
}
